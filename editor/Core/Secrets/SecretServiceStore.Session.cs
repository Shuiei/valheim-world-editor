using Tmds.DBus.Protocol;

namespace TerrainEditor.App;

public sealed partial class SecretServiceStore
{
    /// <summary>
    /// One conversation with the Secret Service: its calls (https://specifications.freedesktop.org/secret-service), and
    /// its questions to the user, waited for until the conversation is stopped.
    /// </summary>
    private sealed class Session : IDisposable
    {
        private const string Service = "org.freedesktop.secrets";
        private const string Root = "/org/freedesktop/secrets";
        private const string ServiceInterface = "org.freedesktop.Secret.Service";
        private const string CollectionInterface = "org.freedesktop.Secret.Collection";
        private const string ItemInterface = "org.freedesktop.Secret.Item";
        private const string PromptInterface = "org.freedesktop.Secret.Prompt";

        /// <summary>The path that stands for "none".</summary>
        private const string None = "/";

        /// <summary>How long a call may take that asks the user nothing (the first one may start the service).</summary>
        private static readonly TimeSpan CallLimit = TimeSpan.FromSeconds(20);

        private readonly DBusConnection _bus;
        private readonly CancellationToken _stop;
        private readonly CancellationTokenRegistration _stopping;
        private string _session = None;

        private Session(string address, CancellationToken stop)
        {
            _bus = new DBusConnection(address);
            _stop = stop;
            // Closing the connection also takes back a question still in front of the user.
            _stopping = stop.Register(_bus.Dispose);
        }

        /// <summary>Connects to the bus, without asking the service anything.</summary>
        internal static async Task<Session> Connect(string? address, CancellationToken stop)
        {
            if (address == null)
            {
                throw new SecretStoreException(SecretTrouble.NoStore, "there is no session bus");
            }
            Session? session = null;
            try
            {
                session = new Session(address, stop);
                await session._bus.ConnectAsync().AsTask().WaitAsync(CallLimit, stop).ConfigureAwait(false);
                return session;
            }
            catch (Exception ex) when (ex is DBusExceptionBase or ArgumentException or TimeoutException)
            {
                session?.Dispose();
                throw new SecretStoreException(SecretTrouble.NoStore, "the session bus could not be reached: " + ex.Message, ex);
            }
        }

        /// <summary>Connects, and opens a session with the service (starting it when the bus can).</summary>
        internal static async Task<Session> Open(string? address, CancellationToken stop)
        {
            Session session = await Connect(address, stop).ConfigureAwait(false);
            try
            {
                session._session = await session.Call(Root, ServiceInterface, "OpenSession", "sv", static (ref MessageWriter w) =>
                {
                    w.WriteString("plain");
                    w.WriteVariantString("");
                }, static (ref Reader r) =>
                {
                    r.ReadVariantValue();
                    return r.ReadObjectPathAsString();
                }).ConfigureAwait(false);
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        /// <summary>Whether a program offers the service, or the bus can start one.</summary>
        internal async Task<bool> ServiceExists() =>
            (await Told(_bus.ListServicesAsync()).ConfigureAwait(false)).Contains(Service)
            || (await Told(_bus.ListActivatableServicesAsync()).ConfigureAwait(false)).Contains(Service);

        /// <summary>The item kept under a name, unlocked; null when there is none.</summary>
        internal async Task<string?> Find(string key)
        {
            var (open, locked) = await Call(Root, ServiceInterface, "SearchItems", "a{ss}", (ref MessageWriter w) => WriteAttributes(ref w, key),
                static (ref Reader r) => (r.ReadArrayOfObjectPath(), r.ReadArrayOfObjectPath())).ConfigureAwait(false);
            if (open.Length > 0)
            {
                return open[0].ToString();
            }
            if (locked.Length == 0)
            {
                return null;
            }
            await Unlock(locked[0].ToString()).ConfigureAwait(false);
            return locked[0].ToString();
        }

        /// <summary>The keyring new secrets go in; null when there is none and none is to be made.</summary>
        /// <param name="make">Make one when there is none: the service asks the user for its password.</param>
        internal async Task<string?> DefaultCollection(bool make)
        {
            string collection = await Call(Root, ServiceInterface, "ReadAlias", "s", static (ref MessageWriter w) => w.WriteString("default"),
                static (ref Reader r) => r.ReadObjectPathAsString()).ConfigureAwait(false);
            if (collection != None)
            {
                return collection;
            }
            if (!make)
            {
                return null;
            }
            var (made, prompt) = await Call(Root, ServiceInterface, "CreateCollection", "a{sv}s", static (ref MessageWriter w) =>
            {
                w.WriteDictionary([new KeyValuePair<string, VariantValue>("org.freedesktop.Secret.Collection.Label", "Default")]);
                w.WriteString("default");
            }, TwoPaths).ConfigureAwait(false);
            VariantValue? answer = await Ask(prompt).ConfigureAwait(false);
            return made != None ? made : answer?.GetObjectPathAsString();
        }

        /// <summary>Unlocks a keyring or an item, asking the user when the service needs to.</summary>
        /// <param name="path">The keyring or the item.</param>
        /// <returns>False when it was not locked.</returns>
        internal async Task<bool> Unlock(string path)
        {
            var (_, prompt) = await Call(Root, ServiceInterface, "Unlock", "ao", (ref MessageWriter w) => w.WriteArray(new ObjectPath[] { path }),
                static (ref Reader r) => (r.ReadArrayOfObjectPath(), r.ReadObjectPathAsString())).ConfigureAwait(false);
            return await Ask(prompt).ConfigureAwait(false) != null;
        }

        /// <summary>An item's secret.</summary>
        internal Task<string> GetSecret(string item) =>
            Call(item, ItemInterface, "GetSecret", "o", (ref MessageWriter w) => w.WriteObjectPath(_session), static (ref Reader r) =>
            {
                r.AlignStruct();
                r.ReadObjectPathAsString();
                r.ReadArrayOfByte();
                return System.Text.Encoding.UTF8.GetString(r.ReadArrayOfByte());
            });

        /// <summary>Puts another secret in an item.</summary>
        internal async Task SetSecret(string item, string secret) =>
            await Call(item, ItemInterface, "SetSecret", "(oayays)", (ref MessageWriter w) => WriteSecret(ref w, secret), Nothing).ConfigureAwait(false);

        /// <summary>Makes an item in a keyring.</summary>
        internal async Task Create(string collection, string key, string secret)
        {
            var (_, prompt) = await Call(collection, CollectionInterface, "CreateItem", "a{sv}(oayays)b", (ref MessageWriter w) =>
            {
                ArrayStart properties = w.WriteDictionaryStart();
                w.WriteDictionaryEntryStart();
                w.WriteString(ItemInterface + ".Label");
                w.WriteVariantString($"{Application}: {key}");
                w.WriteDictionaryEntryStart();
                w.WriteString(ItemInterface + ".Attributes");
                w.WriteSignature("a{ss}");
                WriteAttributes(ref w, key);
                w.WriteDictionaryEnd(properties);
                WriteSecret(ref w, secret);
                w.WriteBool(true);
            }, TwoPaths).ConfigureAwait(false);
            await Ask(prompt).ConfigureAwait(false);
        }

        /// <summary>Removes an item.</summary>
        internal async Task Delete(string item) =>
            await Ask(await Call(item, ItemInterface, "Delete", null, null, static (ref Reader r) => r.ReadObjectPathAsString()).ConfigureAwait(false)).ConfigureAwait(false);

        /// <inheritdoc/>
        public void Dispose()
        {
            _stopping.Dispose();
            _bus.Dispose();
        }

        /// <summary>
        /// Has the service ask the user what it needs to (its own window), and waits for the answer.
        /// </summary>
        /// <param name="prompt">The question's path; "/": there is none.</param>
        /// <returns>What came of it, or null when there was nothing to ask.</returns>
        /// <exception cref="SecretStoreException">The user closed the question.</exception>
        private async Task<VariantValue?> Ask(string prompt)
        {
            if (prompt == None)
            {
                return null;
            }
            var answer = new TaskCompletionSource<(bool Dismissed, VariantValue Result)>(TaskCreationOptions.RunContinuationsAsynchronously);
            using IDisposable watch = await Told(_bus.WatchSignalAsync(Service, prompt, PromptInterface, "Completed", static (Message m, object? _) =>
            {
                Reader r = m.GetBodyReader();
                return (r.ReadBool(), r.ReadVariantValue());
            }, (Notification<(bool, VariantValue)> said) =>
            {
                if (said.HasValue)
                {
                    answer.TrySetResult(said.Value);
                }
                else if (said.Exception is { } ex)
                {
                    answer.TrySetException(ex);
                }
            }, ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed, false, null).AsTask()).ConfigureAwait(false);
            await Call(prompt, PromptInterface, "Prompt", "s", static (ref MessageWriter w) => w.WriteString(""), Nothing).ConfigureAwait(false);
            var (dismissed, result) = await Told(answer.Task, Timeout.InfiniteTimeSpan).ConfigureAwait(false);
            return dismissed ? throw new SecretStoreException(SecretTrouble.Locked, "it was not unlocked") : result;
        }

        /// <summary>What finds the editor's secrets again: its name, and the secret's.</summary>
        private static void WriteAttributes(ref MessageWriter w, string key)
        {
            ArrayStart all = w.WriteDictionaryStart();
            foreach (var (name, value) in new[] { ("application", Application), ("key", key) })
            {
                w.WriteDictionaryEntryStart();
                w.WriteString(name);
                w.WriteString(value);
            }
            w.WriteDictionaryEnd(all);
        }

        /// <summary>A secret as the protocol has it: the session, no parameters, the text, what it is.</summary>
        private void WriteSecret(ref MessageWriter w, string secret)
        {
            w.WriteStructureStart();
            w.WriteObjectPath(_session);
            w.WriteArray(Array.Empty<byte>());
            w.WriteArray(System.Text.Encoding.UTF8.GetBytes(secret));
            w.WriteString("text/plain; charset=utf8");
        }

        private static (string, string) TwoPaths(ref Reader r) => (r.ReadObjectPathAsString(), r.ReadObjectPathAsString());

        private static bool Nothing(ref Reader r) => true;

        /// <summary>Writes a call's arguments.</summary>
        private delegate void Write(ref MessageWriter w);

        /// <summary>Reads a call's answer.</summary>
        private delegate T Read<T>(ref Reader r);

        /// <summary>Calls the service.</summary>
        /// <param name="path">The object.</param>
        /// <param name="on">Its interface.</param>
        /// <param name="member">The method.</param>
        /// <param name="signature">The arguments' types, or null for none.</param>
        /// <param name="write">Writes the arguments.</param>
        /// <param name="read">Reads the answer.</param>
        private Task<T> Call<T>(string path, string on, string member, string? signature, Write? write, Read<T> read)
        {
            MessageBuffer message;
            MessageWriter w = _bus.GetMessageWriter();
            try
            {
                w.WriteMethodCallHeader(Service, path, on, member, signature);
                write?.Invoke(ref w);
                message = w.CreateMessage();
            }
            finally
            {
                w.Dispose();
            }
            return Told(_bus.CallMethodAsync(message, static (Message m, object? state) =>
            {
                Reader r = m.GetBodyReader();
                return ((Read<T>)state!)(ref r);
            }, read));
        }

        /// <summary>Waits for an answer, what goes wrong told as the store's trouble.</summary>
        /// <param name="answer">What is waited for.</param>
        /// <param name="limit">How long; null: a call's.</param>
        private async Task<T> Told<T>(Task<T> answer, TimeSpan? limit = null)
        {
            try
            {
                return await answer.WaitAsync(limit ?? CallLimit, _stop).ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                throw new SecretStoreException(SecretTrouble.NoAnswer, "the Secret Service did not answer", ex);
            }
            catch (DBusErrorReplyException ex)
            {
                throw new SecretStoreException(TroubleOf(ex.ErrorName), $"{ex.ErrorMessage} ({ex.ErrorName})", ex);
            }
            catch (DBusExceptionBase ex)
            {
                throw new SecretStoreException(SecretTrouble.Failed, ex.Message, ex);
            }
        }
    }

    /// <summary>What an error's name on the bus means for the user.</summary>
    /// <param name="error">The name.</param>
    internal static SecretTrouble TroubleOf(string error) => error switch
    {
        "org.freedesktop.Secret.Error.IsLocked" => SecretTrouble.Locked,
        "org.freedesktop.DBus.Error.ServiceUnknown" or "org.freedesktop.DBus.Error.NameHasNoOwner" => SecretTrouble.NoStore,
        "org.freedesktop.DBus.Error.NoReply" or "org.freedesktop.DBus.Error.Timeout" or "org.freedesktop.DBus.Error.TimedOut" => SecretTrouble.NoAnswer,
        _ when error.StartsWith("org.freedesktop.DBus.Error.Spawn.", StringComparison.Ordinal) => SecretTrouble.NoStore,
        _ => SecretTrouble.Failed,
    };
}
