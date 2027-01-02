using System;
using Bastion.Client.Controls;
using Gum.Wireframe;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Controls;

[Collection(nameof(GlobalKeyboardCollectionDefinition))]
public sealed class TestKeyboardHold : IDisposable
{
    private readonly IInputReceiver _field = Substitute.For<IInputReceiver>();
    private readonly KeyboardHold _keyboardHold = new();

    public TestKeyboardHold()
    {
        InteractiveGue.CurrentInputReceiver = _field;
    }

    public void Dispose()
    {
        InteractiveGue.CurrentInputReceiver = null;
    }

    [Fact]
    public void Take_FocusedField_LeavesTheField()
    {
        _keyboardHold.Take();

        Assert.Null(InteractiveGue.CurrentInputReceiver);
    }

    [Fact]
    public void GiveBack_OnlyHolder_ReturnsToTheField()
    {
        _keyboardHold.Take();

        _keyboardHold.GiveBack();

        Assert.Same(_field, InteractiveGue.CurrentInputReceiver);
    }

    [Fact]
    public void GiveBack_AnotherHolderLeft_KeepsTheKeyboard()
    {
        _keyboardHold.Take();
        _keyboardHold.Take();

        _keyboardHold.GiveBack();

        Assert.Null(InteractiveGue.CurrentInputReceiver);
    }

    [Fact]
    public void GiveBack_LastOfTwoHolders_ReturnsToTheField()
    {
        _keyboardHold.Take();
        _keyboardHold.Take();
        _keyboardHold.GiveBack();

        _keyboardHold.GiveBack();

        Assert.Same(_field, InteractiveGue.CurrentInputReceiver);
    }

    [Fact]
    public void GiveBack_NewFieldFocused_KeepsTheNewField()
    {
        IInputReceiver newField = Substitute.For<IInputReceiver>();
        _keyboardHold.Take();
        InteractiveGue.CurrentInputReceiver = newField;

        _keyboardHold.GiveBack();

        Assert.Same(newField, InteractiveGue.CurrentInputReceiver);
    }

    [Fact]
    public void GiveBack_ForgottenField_LeavesNoFieldFocused()
    {
        _keyboardHold.Take();
        _keyboardHold.ForgetField();

        _keyboardHold.GiveBack();

        Assert.Null(InteractiveGue.CurrentInputReceiver);
    }

    [Fact]
    public void Take_AfterGivingBack_ForgetsTheOldField()
    {
        _keyboardHold.Take();
        _keyboardHold.GiveBack();
        InteractiveGue.CurrentInputReceiver = null;
        _keyboardHold.Take();

        _keyboardHold.GiveBack();

        Assert.Null(InteractiveGue.CurrentInputReceiver);
    }
}
