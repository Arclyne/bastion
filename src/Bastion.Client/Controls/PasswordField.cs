using Bastion.Client.Theme;
using Gum;
using Gum.Forms.Controls;

namespace Bastion.Client.Controls;

public sealed class PasswordField : PasswordBox
{
    private readonly FieldSkin _skin;

    public PasswordField()
    {
        _skin = FieldSkin.CreateAndAttach(this);
        SingleLineInput.Attach(this);
    }

    public bool HasError
    {
        get => _skin.HasError;
        set => _skin.HasError = value;
    }

    protected override void HandlePaste()
    {
        string pastedText = GumService.Default.Clipboard?.GetText(HandlePaste) ?? string.Empty;
        TextCompositionEventArgs composition = RaisePreviewTextInput(pastedText);
        if (composition.Handled)
        {
            return;
        }

        base.HandlePaste();
    }
}
