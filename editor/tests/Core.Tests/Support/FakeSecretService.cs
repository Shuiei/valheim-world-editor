using System.Text;
using Tmds.DBus.Protocol;

namespace WorldEditor.Tests;

/// <summary>
/// A Secret Service of the tests' own, on their own bus: one keyring that can be missing or locked, whose questions to
/// the user are answered, dismissed or left open as the test says.
/// </summary>
public sealed class FakeSecretService : IPathMethodHandler, IDisposable
{
    private const string Root = "/org/freedesktop/secrets", Keyring = Root + "/collection/login", Question = Root + "/prompt/1";

    private readonly DBusConnection _bus;
    private readonly Dictionary<string, (Dictionary<string, string> Attributes, string Secret)> _items = [];
    private int _made;

    /// <summary>What the question that is asked next does once it is answered, and what it gives.</summary>
    private Func<VariantValue> _answered = () => VariantValue.String("");

    private FakeSecretService(string address) => _bus = new DBusConnection(address);

    /// <summary>Offers the service on a bus.</summary>
    public static async Task<FakeSecretService> Start(string address)
    {
        var service = new FakeSecretService(address);
        await service._bus.ConnectAsync();
        service._bus.AddMethodHandler(service);
        await service._bus.RequestNameAsync("org.freedesktop.secrets");
        return service;
    }

    /// <summary>Whether there is a keyring at all.</summary>
    public bool HasKeyring { get; set; } = true;

    /// <summary>Whether the keyring is locked.</summary>
    public bool Locked { get; set; }

    /// <summary>Whether a locked keyring says nothing of what it holds.</summary>
    public bool HidesLocked { get; set; }

    /// <summary>What the user does with a question: true answers it, false closes it, null leaves it open.</summary>
    public bool? User { get; set; } = true;

    /// <summary>The method that fails, and the error's name.</summary>
    public (string Method, string Error)? Fails { get; set; }

    /// <summary>How many questions the user was asked.</summary>
    public int Questions { get; private set; }

    /// <summary>The secrets kept, with their attributes.</summary>
    public IReadOnlyCollection<(Dictionary<string, string> Attributes, string Secret)> Items => _items.Values;

    /// <inheritdoc/>
    public string Path => Root;

    /// <inheritdoc/>
    public bool HandlesChildPaths => true;

    /// <inheritdoc/>
    public ValueTask HandleMethodAsync(MethodContext context)
    {
        string method = context.Request.MemberAsString ?? "", path = context.Request.PathAsString ?? "";
        if (Fails is { } fails && fails.Method == method)
        {
            context.ReplyError(fails.Error, "the test says so");
            return default;
        }
        Reader r = context.Request.GetBodyReader();
        switch (method)
        {
            case "OpenSession":
                Reply(context, "vo", static (ref MessageWriter w) =>
                {
                    w.WriteVariantString("");
                    w.WriteObjectPath(Root + "/session/1");
                });
                break;
            case "ReadAlias":
                Reply(context, "o", (ref MessageWriter w) => w.WriteObjectPath(HasKeyring ? Keyring : "/"));
                break;
            case "CreateCollection":
                Ask(context, "oo", "/", () =>
                {
                    HasKeyring = true;
                    return VariantValue.ObjectPath(Keyring);
                });
                break;
            case "SearchItems":
                Search(context, ReadAttributes(ref r));
                break;
            case "Unlock":
                Unlock(context);
                break;
            case "GetSecret":
                byte[] secret = Encoding.UTF8.GetBytes(_items[path].Secret);
                Reply(context, "(oayays)", (ref MessageWriter w) => WriteSecret(ref w, secret));
                break;
            case "SetSecret":
                _items[path] = (_items[path].Attributes, ReadSecret(ref r));
                Reply(context, null, null);
                break;
            case "CreateItem":
                Create(context, ref r);
                break;
            case "Delete":
                _items.Remove(path);
                Reply(context, "o", static (ref MessageWriter w) => w.WriteObjectPath("/"));
                break;
            case "Prompt":
                Reply(context, null, null);
                Questions++;
                Answer();
                break;
            default:
                context.ReplyUnknownMethodError();
                break;
        }
        return default;
    }

    private void Search(MethodContext context, Dictionary<string, string> wanted)
    {
        ObjectPath[] found = [.. _items.Where(i => wanted.All(a => i.Value.Attributes.GetValueOrDefault(a.Key) == a.Value)).Select(i => new ObjectPath(i.Key))];
        Reply(context, "aoao", (ref MessageWriter w) =>
        {
            w.WriteArray(Locked ? [] : found);
            w.WriteArray(Locked && !HidesLocked ? found : []);
        });
    }

    private void Unlock(MethodContext context)
    {
        if (!Locked)
        {
            Reply(context, "aoo", static (ref MessageWriter w) =>
            {
                w.WriteArray(Array.Empty<ObjectPath>());
                w.WriteObjectPath("/");
            });
            return;
        }
        _answered = () =>
        {
            Locked = false;
            return VariantValue.String("unlocked");
        };
        Reply(context, "aoo", static (ref MessageWriter w) =>
        {
            w.WriteArray(Array.Empty<ObjectPath>());
            w.WriteObjectPath(Question);
        });
    }

    private void Create(MethodContext context, ref Reader r)
    {
        Dictionary<string, string> attributes = [];
        ArrayEnd end = r.ReadDictionaryStart();
        while (r.HasNext(end))
        {
            r.AlignStruct();
            string name = r.ReadString();
            VariantValue value = r.ReadVariantValue();
            if (name.EndsWith(".Attributes", StringComparison.Ordinal))
            {
                attributes = value.GetDictionary<string, string>();
            }
        }
        string path = $"{Keyring}/{++_made}";
        _items[path] = (attributes, ReadSecret(ref r));
        Reply(context, "oo", (ref MessageWriter w) =>
        {
            w.WriteObjectPath(path);
            w.WriteObjectPath("/");
        });
    }

    /// <summary>Answers with a question for the user, and what it does once answered.</summary>
    private void Ask(MethodContext context, string signature, string first, Func<VariantValue> answered)
    {
        _answered = answered;
        Reply(context, signature, (ref MessageWriter w) =>
        {
            w.WriteObjectPath(first);
            w.WriteObjectPath(Question);
        });
    }

    /// <summary>The user's answer to the question, told to all.</summary>
    private void Answer()
    {
        if (User is not { } yes)
        {
            return;
        }
        VariantValue result = yes ? _answered() : VariantValue.String("");
        MessageWriter w = _bus.GetMessageWriter();
        w.WriteSignalHeader(null, Question, "org.freedesktop.Secret.Prompt", "Completed", "bv");
        w.WriteBool(!yes);
        w.WriteVariant(result);
        MessageBuffer said = w.CreateMessage();
        w.Dispose();
        _bus.TrySendMessage(said);
    }

    private static Dictionary<string, string> ReadAttributes(ref Reader r)
    {
        var all = new Dictionary<string, string>();
        ArrayEnd end = r.ReadDictionaryStart();
        while (r.HasNext(end))
        {
            r.AlignStruct();
            string name = r.ReadString();
            all[name] = r.ReadString();
        }
        return all;
    }

    private static string ReadSecret(ref Reader r)
    {
        r.AlignStruct();
        r.ReadObjectPathAsString();
        r.ReadArrayOfByte();
        return Encoding.UTF8.GetString(r.ReadArrayOfByte());
    }

    private static void WriteSecret(ref MessageWriter w, byte[] secret)
    {
        w.WriteStructureStart();
        w.WriteObjectPath(Root + "/session/1");
        w.WriteArray(Array.Empty<byte>());
        w.WriteArray(secret);
        w.WriteString("text/plain");
    }

    private delegate void Write(ref MessageWriter w);

    private static void Reply(MethodContext context, string? signature, Write? write)
    {
        MessageWriter w = context.CreateReplyWriter(signature);
        write?.Invoke(ref w);
        MessageBuffer reply = w.CreateMessage();
        w.Dispose();
        context.Reply(reply);
    }

    /// <inheritdoc/>
    public void Dispose() => _bus.Dispose();
}
