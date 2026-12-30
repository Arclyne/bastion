using System;
using System.Collections.Generic;
using System.ComponentModel;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.Data;
using log4net;

namespace Bastion.Client.Screens.Registration;

public sealed class RegistrationView : ScreenView, IDismissibleScreen, IFocusableScreen
{
    private const float HeaderY = 40;
    private const float BodyY = 128;
    private const float ContentWidth = EntranceMetrics.ColumnWidth;
    private const float LogoSize = 40;
    private const float HeaderSpacing = 12;
    private const float HeaderTitleOffsetY = 6;
    private const float ProgressSpacing = 14;
    private const float StepDotsOffsetY = 3;
    private const float StepSpacing = 12;
    private const float FieldSpacing = 7;
    private const float FieldHeight = 50;
    private const float DayFieldWidth = 90;
    private const float MonthFieldWidth = 90;
    private const float YearFieldWidth = 130;
    private const float DatePartSpacing = 12;
    private const float SuggestionHeight = 38;
    private const float SuggestionSpacing = 8;
    private const float RuleSpacing = 4;
    private const float ReviewRowSpacing = 14;
    private const float ReviewTextSpacing = 2;
    private const float ChangeButtonWidth = 100;
    private const float ChangeButtonHeight = 36;
    private const float ReviewValueWidth = ContentWidth - ChangeButtonWidth;
    private const float NavigationHeight = 52;
    private const float BackButtonWidth = 150;
    private const float ForwardButtonWidth = 200;
    private const float NavigationButtonHeight = 50;
    private const float CancelButtonWidth = 110;
    private const float CancelButtonHeight = ScreenMetrics.MenuPillHeight;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RegistrationView));
    private static readonly InverseBooleanConverter _inverseBooleanConverter = new();

    private readonly RegistrationViewModel _viewModel;
    private readonly TextField _nicknameTextField;
    private readonly StackPanel _suggestionRowsStackPanel;
    private readonly Dictionary<RegistrationStep, InputChain> _inputChainsByStep = [];

    public RegistrationView(RegistrationViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        _nicknameTextField = CreateAnswerField(nameof(RegistrationViewModel.Nickname), ContentWidth);
        _suggestionRowsStackPanel = new StackPanel
        {
            Spacing = SuggestionSpacing,
        };
        BindingContext = viewModel;
        StackPanel headerStackPanel = CreateHeader();
        StackPanel bodyStackPanel = CreateBody();
        Button cancelButton = CreateCancelButton();
        AddChild(headerStackPanel);
        AddChild(bodyStackPanel);
        AddChild(cancelButton);
        EntranceBackdrop.Apply(Visual);
        AddDiscardDialog();
        AddUnderAgeDialog();
        AddEmailInUseDialog();
        AddOutcomeUnknownDialog();
        AddServerFailureDialog();
        viewModel.PropertyChanged += HandleViewModelPropertyChanged;
    }

    public override SceneBackdrop Backdrop => SceneBackdrop.Entrance;

    public void DismissTopmost()
    {
        if (_viewModel.CloseOpenDialog())
        {
            FocusFirstField();
            return;
        }

        _viewModel.AskToDiscardRegistration();
    }

    public void FocusFirstField()
    {
        bool isReady = IsOnScreen() && _viewModel.IsIdle && !_viewModel.HasOpenDialog();
        if (!isReady)
        {
            return;
        }

        InputChain? inputChain = _inputChainsByStep.GetValueOrDefault(_viewModel.CurrentStep);
        if (inputChain is null)
        {
            return;
        }

        inputChain.FocusFirst();
    }

    private void LinkInputs(RegistrationStep step, params TextBoxBase[] inputs)
    {
        var inputChain = new InputChain(inputs);
        inputChain.Committed += HandleNextRequested;
        _inputChainsByStep.Add(step, inputChain);
    }

    private void RunAndFocus(Action action)
    {
        action();
        FocusFirstField();
    }

    private static StackPanel CreateHeader()
    {
        var headerStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = HeaderSpacing,
            X = EntranceMetrics.ColumnX,
            Y = HeaderY,
        };
        Panel logoPanel = EntranceArt.CreateLogo(LogoSize);
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.RegistrationTitle), TextStyleCatalog.DialogTitle);
        titleLabel.Y = HeaderTitleOffsetY;
        headerStackPanel.AddChild(logoPanel);
        headerStackPanel.AddChild(titleLabel);
        return headerStackPanel;
    }

    private StackPanel CreateBody()
    {
        var bodyStackPanel = new StackPanel
        {
            X = EntranceMetrics.ColumnX,
            Y = BodyY,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = EntranceMetrics.ColumnSpacing,
        };
        StackPanel progressStackPanel = CreateProgress();
        StackPanel stepsStackPanel = CreateSteps();
        NoticeBox noticeBox = CreateNotice();
        Panel navigationPanel = CreateNavigation();
        bodyStackPanel.AddChild(progressStackPanel);
        bodyStackPanel.AddChild(stepsStackPanel);
        bodyStackPanel.AddChild(noticeBox);
        bodyStackPanel.AddChild(navigationPanel);
        return bodyStackPanel;
    }

    private static StackPanel CreateProgress()
    {
        var stepDots = new StepDots(RegistrationViewModel.QuestionCount)
        {
            Y = StepDotsOffsetY,
        };
        stepDots.SetBinding(nameof(StepDots.CurrentStepNumber), nameof(RegistrationViewModel.StepNumber));
        Label stepLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RegistrationViewModel.StepCaption),
            TextStyleCatalog.StepKicker);
        var progressStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ProgressSpacing,
        };
        progressStackPanel.AddChild(stepDots);
        progressStackPanel.AddChild(stepLabel);
        return progressStackPanel;
    }

    private StackPanel CreateSteps()
    {
        var stepsStackPanel = new StackPanel();
        StackPanel birthDateStepStackPanel = CreateBirthDateStep();
        StackPanel nicknameStepStackPanel = CreateNicknameStep();
        StackPanel emailStepStackPanel = CreateEmailStep();
        StackPanel passwordStepStackPanel = CreatePasswordStep();
        StackPanel termsStepStackPanel = CreateTermsStep();
        StackPanel reviewStepStackPanel = CreateReviewStep();
        stepsStackPanel.AddChild(birthDateStepStackPanel);
        stepsStackPanel.AddChild(nicknameStepStackPanel);
        stepsStackPanel.AddChild(emailStepStackPanel);
        stepsStackPanel.AddChild(passwordStepStackPanel);
        stepsStackPanel.AddChild(termsStepStackPanel);
        stepsStackPanel.AddChild(reviewStepStackPanel);
        return stepsStackPanel;
    }

    private static void BindEnabledToIdle(FrameworkElement control)
    {
        control.SetBinding(nameof(IsEnabled), nameof(RegistrationViewModel.IsIdle));
    }

    private static StackPanel CreateStep(string visibilityProperty, string questionKey, params FrameworkElement[] parts)
    {
        var stepStackPanel = new StackPanel
        {
            Spacing = StepSpacing,
        };
        stepStackPanel.SetBinding(nameof(IsVisible), visibilityProperty);
        Label questionLabel = CreateWrappedLabel(questionKey, TextStyleCatalog.EntranceQuestion, ContentWidth);
        stepStackPanel.AddChild(questionLabel);
        foreach (FrameworkElement part in parts)
        {
            stepStackPanel.AddChild(part);
        }

        return stepStackPanel;
    }

    private static Label CreateWrappedLabel(string textKey, TextStyle style, float width)
    {
        Label label = style.CreateFixedWidthLabel(width);
        label.Text = textKey;
        return label;
    }

    private StackPanel CreateBirthDateStep()
    {
        Label hintLabel = CreateWrappedLabel(
            nameof(Strings.RegistrationBirthDateHint),
            TextStyleCatalog.Hint,
            ContentWidth);
        StackPanel datePartsStackPanel = CreateDateParts();
        Label invalidLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationBirthDateInvalid));
        return CreateStep(
            nameof(RegistrationViewModel.IsBirthDateStep),
            nameof(Strings.RegistrationBirthDateQuestion),
            hintLabel,
            datePartsStackPanel,
            invalidLabel);
    }

    private StackPanel CreateDateParts()
    {
        TextField dayTextField = CreateAnswerField(nameof(RegistrationViewModel.BirthDayOfMonthText), DayFieldWidth);
        TextField monthTextField = CreateAnswerField(nameof(RegistrationViewModel.BirthMonthText), MonthFieldWidth);
        TextField yearTextField = CreateAnswerField(nameof(RegistrationViewModel.BirthYearText), YearFieldWidth);
        LinkInputs(RegistrationStep.BirthDate, dayTextField, monthTextField, yearTextField);
        StackPanel dayStackPanel = CreateFieldGroup(nameof(Strings.RegistrationDayLabel), dayTextField);
        StackPanel monthStackPanel = CreateFieldGroup(nameof(Strings.RegistrationMonthLabel), monthTextField);
        StackPanel yearStackPanel = CreateFieldGroup(nameof(Strings.RegistrationYearLabel), yearTextField);
        var datePartsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = DatePartSpacing,
        };
        datePartsStackPanel.AddChild(dayStackPanel);
        datePartsStackPanel.AddChild(monthStackPanel);
        datePartsStackPanel.AddChild(yearStackPanel);
        return datePartsStackPanel;
    }

    private static StackPanel CreateFieldGroup(string captionKey, FrameworkElement input)
    {
        var groupStackPanel = new StackPanel
        {
            Spacing = FieldSpacing,
        };
        Label captionLabel = ViewFactory.CreateLabel(captionKey, TextStyleCatalog.FieldLabel);
        groupStackPanel.AddChild(captionLabel);
        groupStackPanel.AddChild(input);
        return groupStackPanel;
    }

    private static Label CreateInvalidAnswerLabel(string messageKey)
    {
        Label invalidLabel = CreateWrappedLabel(messageKey, TextStyleCatalog.FieldError, ContentWidth);
        invalidLabel.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.IsInvalidAnswerShown));
        return invalidLabel;
    }

    private StackPanel CreateNicknameStep()
    {
        Label hintLabel = CreateWrappedLabel(
            nameof(Strings.RegistrationNicknameHint),
            TextStyleCatalog.Hint,
            ContentWidth);
        LinkInputs(RegistrationStep.Nickname, _nicknameTextField);
        Label invalidLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationNicknameInvalid));
        StackPanel suggestionsStackPanel = CreateSuggestions();
        return CreateStep(
            nameof(RegistrationViewModel.IsNicknameStep),
            nameof(Strings.RegistrationNicknameQuestion),
            hintLabel,
            _nicknameTextField,
            invalidLabel,
            suggestionsStackPanel);
    }

    private static TextField CreateAnswerField(string answerProperty, float width)
    {
        var answerTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = width,
            Height = FieldHeight,
        };
        answerTextField.SetBinding(nameof(TextField.Text), answerProperty);
        answerTextField.SetBinding(nameof(TextField.HasError), nameof(RegistrationViewModel.HasAnswerError));
        BindEnabledToIdle(answerTextField);
        SingleLineInput.Attach(answerTextField);
        return answerTextField;
    }

    private StackPanel CreateSuggestions()
    {
        var suggestionsStackPanel = new StackPanel
        {
            Spacing = SuggestionSpacing,
        };
        suggestionsStackPanel.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.HasNicknameSuggestions));
        Label captionLabel = ViewFactory.CreateLabel(
            nameof(Strings.RegistrationSuggestionsLabel),
            TextStyleCatalog.FieldLabel);
        suggestionsStackPanel.AddChild(captionLabel);
        suggestionsStackPanel.AddChild(_suggestionRowsStackPanel);
        return suggestionsStackPanel;
    }

    private StackPanel CreateEmailStep()
    {
        Label hintLabel = CreateWrappedLabel(
            nameof(Strings.RegistrationEmailHint),
            TextStyleCatalog.Hint,
            ContentWidth);
        TextField emailTextField = CreateAnswerField(nameof(RegistrationViewModel.Email), ContentWidth);
        LinkInputs(RegistrationStep.Email, emailTextField);
        Label invalidLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationEmailInvalid));
        return CreateStep(
            nameof(RegistrationViewModel.IsEmailStep),
            nameof(Strings.RegistrationEmailQuestion),
            hintLabel,
            emailTextField,
            invalidLabel);
    }

    private StackPanel CreatePasswordStep()
    {
        PasswordField passwordField = CreatePasswordField(nameof(RegistrationViewModel.Password));
        PasswordField confirmationPasswordField = CreatePasswordField(nameof(RegistrationViewModel.PasswordConfirmation));
        LinkInputs(RegistrationStep.Password, passwordField, confirmationPasswordField);
        StackPanel passwordStackPanel = CreateFieldGroup(nameof(Strings.RegistrationPasswordLabel), passwordField);
        StackPanel confirmationStackPanel = CreateFieldGroup(
            nameof(Strings.RegistrationPasswordConfirmationLabel),
            confirmationPasswordField);
        StackPanel rulesStackPanel = CreatePasswordRules();
        return CreateStep(
            nameof(RegistrationViewModel.IsPasswordStep),
            nameof(Strings.RegistrationPasswordQuestion),
            passwordStackPanel,
            confirmationStackPanel,
            rulesStackPanel);
    }

    private static PasswordField CreatePasswordField(string answerProperty)
    {
        var answerPasswordField = new PasswordField
        {
            Placeholder = string.Empty,
            Width = ContentWidth,
            Height = FieldHeight,
        };
        answerPasswordField.SetBinding(nameof(PasswordField.Password), answerProperty);
        answerPasswordField.SetBinding(nameof(PasswordField.HasError), nameof(RegistrationViewModel.HasAnswerError));
        BindEnabledToIdle(answerPasswordField);
        return answerPasswordField;
    }

    private static StackPanel CreatePasswordRules()
    {
        StackPanel lengthRuleStackPanel = CreatePasswordRule(
            nameof(Strings.RegistrationPasswordLengthRule),
            nameof(RegistrationViewModel.IsPasswordLongEnough));
        StackPanel varietyRuleStackPanel = CreatePasswordRule(
            nameof(Strings.RegistrationPasswordVarietyRule),
            nameof(RegistrationViewModel.IsPasswordVariedEnough));
        StackPanel personalRuleStackPanel = CreatePasswordRule(
            nameof(Strings.RegistrationPasswordPersonalRule),
            nameof(RegistrationViewModel.IsPasswordFreeOfPersonalData));
        var rulesStackPanel = new StackPanel
        {
            Spacing = RuleSpacing,
        };
        rulesStackPanel.AddChild(lengthRuleStackPanel);
        rulesStackPanel.AddChild(varietyRuleStackPanel);
        rulesStackPanel.AddChild(personalRuleStackPanel);
        return rulesStackPanel;
    }

    private static StackPanel CreatePasswordRule(string ruleKey, string isMetProperty)
    {
        Label metLabel = CreateWrappedLabel(ruleKey, TextStyleCatalog.PasswordRuleMet, ContentWidth);
        metLabel.SetBinding(nameof(IsVisible), isMetProperty);
        Label pendingLabel = CreateWrappedLabel(ruleKey, TextStyleCatalog.Hint, ContentWidth);
        var pendingBinding = new Binding(isMetProperty)
        {
            Mode = BindingMode.OneWay,
            Converter = _inverseBooleanConverter,
        };
        pendingLabel.SetBinding(nameof(IsVisible), pendingBinding);
        var ruleStackPanel = new StackPanel();
        ruleStackPanel.AddChild(metLabel);
        ruleStackPanel.AddChild(pendingLabel);
        return ruleStackPanel;
    }

    private static StackPanel CreateTermsStep()
    {
        Label termsLabel = CreateWrappedLabel(
            nameof(Strings.RegistrationTermsText),
            TextStyleCatalog.DialogMessage,
            ContentWidth);
        CheckField acceptCheckField = CreateAcceptTermsCheckField();
        Label requiredLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationTermsRequired));
        return CreateStep(
            nameof(RegistrationViewModel.IsTermsStep),
            nameof(Strings.RegistrationTermsQuestion),
            termsLabel,
            acceptCheckField,
            requiredLabel);
    }

    private static CheckField CreateAcceptTermsCheckField()
    {
        var acceptCheckField = new CheckField(ContentWidth)
        {
            Text = nameof(Strings.RegistrationTermsAccept),
        };
        acceptCheckField.SetBinding(nameof(CheckField.IsChecked), nameof(RegistrationViewModel.HasAcceptedTerms));
        acceptCheckField.SetBinding(nameof(CheckField.HasError), nameof(RegistrationViewModel.HasAnswerError));
        BindEnabledToIdle(acceptCheckField);
        return acceptCheckField;
    }

    private StackPanel CreateReviewStep()
    {
        Panel birthDateRowPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewBirthDate),
            nameof(RegistrationViewModel.ReviewedBirthDate),
            RegistrationStep.BirthDate);
        Panel nicknameRowPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewNickname),
            nameof(RegistrationViewModel.Nickname),
            RegistrationStep.Nickname);
        Panel emailRowPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewEmail),
            nameof(RegistrationViewModel.Email),
            RegistrationStep.Email);
        var rowsStackPanel = new StackPanel
        {
            Spacing = ReviewRowSpacing,
        };
        rowsStackPanel.AddChild(birthDateRowPanel);
        rowsStackPanel.AddChild(nicknameRowPanel);
        rowsStackPanel.AddChild(emailRowPanel);
        Label languageNoteLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RegistrationViewModel.AccountLanguageNote),
            TextStyleCatalog.Hint,
            ContentWidth);
        return CreateStep(
            nameof(RegistrationViewModel.IsReviewStep),
            nameof(Strings.RegistrationReviewQuestion),
            rowsStackPanel,
            languageNoteLabel);
    }

    private Panel CreateReviewRow(string captionKey, string answerProperty, RegistrationStep question)
    {
        Label captionLabel = CreateWrappedLabel(captionKey, TextStyleCatalog.FieldLabel, ReviewValueWidth);
        Label answerLabel = ViewFactory.CreateBoundUntranslatedLabel(
            answerProperty,
            TextStyleCatalog.FieldText,
            ReviewValueWidth);
        var textStackPanel = new StackPanel
        {
            Spacing = ReviewTextSpacing,
        };
        textStackPanel.AddChild(captionLabel);
        textStackPanel.AddChild(answerLabel);
        Button changeButton = ViewFactory.CreateButton(
            nameof(Strings.RegistrationChangeButton),
            ChangeButtonWidth,
            ChangeButtonHeight);
        ButtonSkin.CreateAndAttach(changeButton, ButtonLookCatalog.Plain);
        BindEnabledToIdle(changeButton);
        Action changeAnswer = () => _viewModel.ChangeAnswer(question);
        changeButton.Click += (_, _) => RunAndFocus(changeAnswer);
        changeButton.Anchor(Gum.Wireframe.Anchor.Right);
        var rowPanel = new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        rowPanel.AddChild(textStackPanel);
        rowPanel.AddChild(changeButton);
        return rowPanel;
    }

    private static NoticeBox CreateNotice()
    {
        var noticeBox = new NoticeBox(ContentWidth);
        noticeBox.SetBinding(nameof(NoticeBox.Tone), nameof(RegistrationViewModel.NoticeTone));
        noticeBox.SetBinding(nameof(NoticeBox.Title), nameof(RegistrationViewModel.NoticeTitle));
        noticeBox.SetBinding(nameof(NoticeBox.Message), nameof(RegistrationViewModel.NoticeMessage));
        noticeBox.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.HasNotice));
        return noticeBox;
    }

    private Panel CreateNavigation()
    {
        Button backButton = CreateNavigationButton(
            nameof(Strings.RegistrationBackButton),
            ButtonLookCatalog.Secondary,
            BackButtonWidth);
        backButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.CanGoBack));
        BindEnabledToIdle(backButton);
        backButton.Click += (_, _) => RunAndFocus(_viewModel.GoBack);
        backButton.Anchor(Gum.Wireframe.Anchor.Left);
        Button nextButton = CreateNavigationButton(
            nameof(Strings.RegistrationNextButton),
            ButtonLookCatalog.Primary,
            ForwardButtonWidth);
        nextButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.IsQuestionStep));
        BindEnabledToIdle(nextButton);
        nextButton.Click += HandleNextRequested;
        nextButton.Anchor(Gum.Wireframe.Anchor.Right);
        Button createButton = CreateNavigationButton(
            nameof(Strings.RegistrationCreateButton),
            ButtonLookCatalog.Primary,
            ForwardButtonWidth);
        createButton.SetBinding(nameof(Button.Text), nameof(RegistrationViewModel.CreateButtonTextKey));
        createButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.IsReviewStep));
        createButton.SetBinding(nameof(IsEnabled), nameof(RegistrationViewModel.CanCreateAccount));
        createButton.Click += HandleCreateClick;
        createButton.Anchor(Gum.Wireframe.Anchor.Right);
        var navigationPanel = new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = NavigationHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        navigationPanel.AddChild(backButton);
        navigationPanel.AddChild(nextButton);
        navigationPanel.AddChild(createButton);
        return navigationPanel;
    }

    private static Button CreateNavigationButton(string textKey, ButtonLook buttonLook, float width)
    {
        Button button = ViewFactory.CreateButton(textKey, width, NavigationButtonHeight);
        ButtonSkin.CreateAndAttach(button, buttonLook);
        return button;
    }

    private async void HandleNextRequested(object? sender, EventArgs e)
    {
        if (_viewModel.HasOpenDialog() || IsRepeatedClick())
        {
            FocusFirstField();
            return;
        }

        try
        {
            await _viewModel.GoForward();
            FocusFirstField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The nickname could not be checked because the connection is closed.", ex);
        }
    }

    private async void HandleCreateClick(object? sender, EventArgs e)
    {
        if (IsRepeatedClick())
        {
            return;
        }

        try
        {
            await _viewModel.CreateAccount();
            FocusFirstField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The account could not be created because the connection is closed.", ex);
        }
    }

    private Button CreateCancelButton()
    {
        Button button = ViewFactory.CreateButton(
            nameof(Strings.RegistrationCancelButton),
            CancelButtonWidth,
            CancelButtonHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Pill);
        button.Anchor(Gum.Wireframe.Anchor.TopRight);
        button.X = -ScreenMetrics.MarginX;
        button.Y = ScreenMetrics.MarginY;
        BindEnabledToIdle(button);
        button.Click += (_, _) => _viewModel.AskToDiscardRegistration();
        return button;
    }

    private void AddDiscardDialog()
    {
        ChoiceDialogView discardDialogView = CreateFixedDialog(
            nameof(Strings.RegistrationDiscardTitle),
            nameof(Strings.RegistrationDiscardMessage));
        discardDialogView.AddChoice(
            nameof(Strings.RegistrationDiscardButton),
            ButtonLookCatalog.Danger,
            (_, _) => _viewModel.DiscardRegistration());
        discardDialogView.AddChoice(
            nameof(Strings.RegistrationKeepEditingButton),
            ButtonLookCatalog.Secondary,
            (_, _) => RunAndFocus(_viewModel.KeepEditing));
        AddDialog(discardDialogView, _viewModel, nameof(RegistrationViewModel.IsDiscardDialogOpen));
    }

    private static ChoiceDialogView CreateFixedDialog(string titleKey, string messageKey)
    {
        Label titleLabel = CreateWrappedLabel(titleKey, TextStyleCatalog.DialogTitle, DialogMetrics.ContentWidth);
        Label messageLabel = CreateWrappedLabel(messageKey, TextStyleCatalog.DialogMessage, DialogMetrics.ContentWidth);
        return new ChoiceDialogView(titleLabel, messageLabel);
    }

    private void AddUnderAgeDialog()
    {
        ChoiceDialogView underAgeDialogView = CreateFixedDialog(
            nameof(Strings.RegistrationUnderAgeTitle),
            nameof(Strings.RegistrationUnderAgeMessage));
        underAgeDialogView.AddChoice(
            nameof(Strings.CommonAcceptButton),
            ButtonLookCatalog.Primary,
            (_, _) => _viewModel.ShowLoginAfterUnderAge());
        AddDialog(underAgeDialogView, _viewModel, nameof(RegistrationViewModel.IsUnderAgeDialogOpen));
    }

    private void AddEmailInUseDialog()
    {
        ChoiceDialogView emailInUseDialogView = CreateFixedDialog(
            nameof(Strings.RegistrationEmailInUseTitle),
            nameof(Strings.RegistrationEmailInUseMessage));
        emailInUseDialogView.AddChoice(
            nameof(Strings.RegistrationLogInInsteadButton),
            ButtonLookCatalog.Primary,
            (_, _) => _viewModel.LogInInstead());
        emailInUseDialogView.AddChoice(
            nameof(Strings.RegistrationUseOtherEmailButton),
            ButtonLookCatalog.Secondary,
            (_, _) => RunAndFocus(_viewModel.CloseEmailInUseDialog));
        AddDialog(emailInUseDialogView, _viewModel, nameof(RegistrationViewModel.IsEmailInUseDialogOpen));
    }

    private void AddOutcomeUnknownDialog()
    {
        ChoiceDialogView outcomeUnknownDialogView = CreateFixedDialog(
            nameof(Strings.RegistrationOutcomeUnknownTitle),
            nameof(Strings.RegistrationOutcomeUnknownMessage));
        outcomeUnknownDialogView.AddChoice(
            nameof(Strings.RegistrationLogInInsteadButton),
            ButtonLookCatalog.Primary,
            (_, _) => _viewModel.ShowLoginAfterUnknownOutcome());
        AddDialog(outcomeUnknownDialogView, _viewModel, nameof(RegistrationViewModel.IsOutcomeUnknownDialogOpen));
    }

    private void AddServerFailureDialog()
    {
        Label titleLabel = ViewFactory.CreateBoundLabel(
            nameof(RegistrationViewModel.DialogTitleKey),
            TextStyleCatalog.DialogTitle,
            DialogMetrics.ContentWidth);
        Label messageLabel = ViewFactory.CreateBoundLabel(
            nameof(RegistrationViewModel.DialogMessageKey),
            TextStyleCatalog.DialogMessage,
            DialogMetrics.ContentWidth);
        var serverFailureDialogView = new ChoiceDialogView(titleLabel, messageLabel);
        Button retryButton = serverFailureDialogView.AddChoice(
            nameof(Strings.CommonRetryButton),
            ButtonLookCatalog.Primary,
            HandleRetryClick);
        retryButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.CanRetry));
        serverFailureDialogView.AddChoice(
            nameof(Strings.CommonAcceptButton),
            ButtonLookCatalog.Secondary,
            (_, _) => RunAndFocus(_viewModel.CloseServerFailureDialog));
        AddDialog(serverFailureDialogView, _viewModel, nameof(RegistrationViewModel.IsServerFailureDialogOpen));
    }

    private async void HandleRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.RetryCreateAccount();
            FocusFirstField();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The account retry could not be completed because the connection is closed.", ex);
        }
    }

    private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RegistrationViewModel.NicknameSuggestions))
        {
            return;
        }

        ShowNicknameSuggestions();
    }

    private void ShowNicknameSuggestions()
    {
        ViewFactory.ClearRows(_suggestionRowsStackPanel.Visual);
        foreach (string suggestion in _viewModel.NicknameSuggestions)
        {
            Button suggestionButton = ViewFactory.CreateUntranslatedButton(suggestion, ContentWidth, SuggestionHeight);
            ButtonSkin.CreateAndAttach(suggestionButton, ButtonLookCatalog.Secondary);
            BindEnabledToIdle(suggestionButton);
            Action pickSuggestion = () => PickSuggestion(suggestion);
            suggestionButton.Click += (_, _) => RunAndFocus(pickSuggestion);
            _suggestionRowsStackPanel.AddChild(suggestionButton);
        }
    }

    private void PickSuggestion(string suggestion)
    {
        _viewModel.PickNicknameSuggestion(suggestion);
        _nicknameTextField.CaretIndex = suggestion.Length;
    }
}
