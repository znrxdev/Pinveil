using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Pinveil.Models;

namespace Pinveil.Views;

internal enum ChoiceKind { Primary, Destructive, Cancel }
internal sealed record DialogChoice(string Label, ChoiceKind Kind);

public sealed partial class ChoiceDialog : Window
{
    internal ChoiceDialog(string title, string message, AnimationMode mode, DialogChoice[] options)
    {
        InitializeComponent();
        Classes.Set("animated", mode != AnimationMode.Instant);
        Title = "Pinveil";
        AutomationProperties.SetName(this, title);
        Heading.Text = title;
        MessageText.Text = message;
        Warning.IsVisible = options.Any(option => option.Kind == ChoiceKind.Destructive);

        foreach (var option in options)
        {
            var button = new Button { Content = option.Label, Classes = { "opal" } };
            switch (option.Kind)
            {
                case ChoiceKind.Primary: button.Classes.Add("primary"); break;
                case ChoiceKind.Destructive: button.Classes.Add("danger"); break;
                case ChoiceKind.Cancel:
                    // Escape y Enter parten de la opción segura. La acción
                    // destructiva solo se activa si se elige explícitamente.
                    button.IsCancel = true;
                    button.IsDefault = true;
                    Opened += (_, _) => Dispatcher.UIThread.Post(() => button.Focus(), DispatcherPriority.Input);
                    break;
            }
            button.Click += (_, _) => Close(option.Label);
            Actions.Children.Add(button);
        }
    }
}
