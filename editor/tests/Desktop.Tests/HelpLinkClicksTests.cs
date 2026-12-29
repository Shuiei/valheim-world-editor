using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The links in a documentation page's text under the mouse: a hand over them and not over the text round them, followed by
/// a left click and by no other; an email address leads to a mail.
/// </summary>
public class HelpLinkClicksTests
{
    private const string Shown = "See the map or me@example.com now.";

    [AvaloniaFact]
    public void ALinkHasAHandAndIsFollowedByALeftClick()
    {
        var followed = new List<string>();
        var page = new HelpView("map.md", followed.Add, _ => { }).Build(Markdig.Markdown.Parse("See [the map](select.md) or <me@example.com> <b>now</b>.", HelpDocs.Pipeline));
        var w = new Window { Content = page, Width = 900, Height = 300 };
        w.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            var text = (TextBlock)page.Children[0];
            Assert.Equal(Shown, text.Inlines!.Text);
            using var mouse = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            Point On(string word) => text.TextLayout.HitTestTextPosition(Shown.IndexOf(word, StringComparison.Ordinal) + 1).Center;
            void Move(string word) => text.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, text, mouse, text, On(word), 0, new PointerPointProperties(), KeyModifiers.None));
            bool Release(string word, MouseButton button)
            {
                var e = new PointerReleasedEventArgs(text, mouse, text, On(word), 0, new PointerPointProperties(), KeyModifiers.None, button);
                text.RaiseEvent(e);
                return e.Handled;
            }
            Assert.Null(text.Cursor);
            Move("map");
            Assert.NotNull(text.Cursor);
            Move("now");
            Assert.Null(text.Cursor);

            Assert.False(Release("map", MouseButton.Right));
            Assert.False(Release("See", MouseButton.Left));
            Assert.Empty(followed);
            Assert.True(Release("map", MouseButton.Left));
            Assert.True(Release("me@", MouseButton.Left));
            Assert.Equal(["select.md", "mailto:me@example.com"], followed);
        }
        finally
        {
            w.Close();
        }
    }
}
