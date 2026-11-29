using System;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens;

public sealed class ChoiceDialogView : DialogCard
{
    private readonly StackPanel _choicesStackPanel;

    public ChoiceDialogView(Label titleLabel, Label messageLabel)
    {
        ArgumentNullException.ThrowIfNull(titleLabel);
        ArgumentNullException.ThrowIfNull(messageLabel);

        Anchor(Gum.Wireframe.Anchor.Center);
        _choicesStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DialogMetrics.ButtonSpacing,
        };
        Content.AddChild(titleLabel);
        Content.AddChild(messageLabel);
        Content.AddChild(_choicesStackPanel);
    }

    public Button AddChoice(string textKey, ButtonLook buttonLook, EventHandler handleClick)
    {
        ArgumentNullException.ThrowIfNull(textKey);
        ArgumentNullException.ThrowIfNull(buttonLook);
        ArgumentNullException.ThrowIfNull(handleClick);

        Button choiceButton = CreateDialogButton(textKey, buttonLook);
        choiceButton.Click += handleClick;
        _choicesStackPanel.AddChild(choiceButton);
        return choiceButton;
    }
}
