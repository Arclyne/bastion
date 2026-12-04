using System;
using System.ComponentModel;
using Bastion.Client.Controls;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.Data;
using log4net;

namespace Bastion.Client.Screens.Registration;

public sealed class RegistrationView : ScreenView, IEscapeKeyReceiver
{
    private const float CardMarginTop = 56;
    private const float CardWidth = 520;
    private const float CardPaddingX = 32;
    private const float CardPaddingTop = 28;
    private const float CardPaddingBottom = 26;
    private const int HorizontalSideCount = 2;
    private const float ContentWidth = CardWidth - (CardPaddingX * HorizontalSideCount);
    private const float SectionSpacing = 16;
    private const float HeaderSpacing = 4;
    private const float StepSpacing = 12;
    private const float FieldSpacing = 7;
    private const float FieldHeight = 50;
    private const float LanguagePickerWidth = 220;
    private const float LanguagePickerHeight = 40;
    private const float DayFieldWidth = 90;
    private const float MonthFieldWidth = 90;
    private const float YearFieldWidth = 130;
    private const float DatePartSpacing = 12;
    private const float SuggestionHeight = 38;
    private const float SuggestionSpacing = 8;
    private const float RuleSpacing = 4;
    private const float TermsButtonHeight = 46;
    private const float ReviewRowSpacing = 10;
    private const float ReviewCaptionWidth = 150;
    private const float ChangeButtonWidth = 100;
    private const float ChangeButtonHeight = 36;
    private const float ReviewColumnSpacing = 12;
    private const int ReviewColumnGapCount = 2;

    private const float ReviewValueWidth =
        ContentWidth - ReviewCaptionWidth - ChangeButtonWidth - (ReviewColumnSpacing * ReviewColumnGapCount);

    private const float NavigationSpacing = 12;
    private const int NavigationButtonsPerRow = 2;
    private const float NavigationButtonWidth = (ContentWidth - NavigationSpacing) / NavigationButtonsPerRow;
    private const float NavigationButtonHeight = 50;
    private const float CancelButtonWidth = 110;
    private const float CancelButtonHeight = ScreenMetrics.MenuPillHeight;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RegistrationView));
    private static readonly InverseBooleanConverter _inverseBooleanConverter = new InverseBooleanConverter();

    private readonly RegistrationViewModel _viewModel;
    private readonly ILanguageService _languages;
    private readonly StackPanel _suggestionRowsStackPanel;

    public RegistrationView(RegistrationViewModel viewModel, ILanguageService languages)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(languages);

        _viewModel = viewModel;
        _languages = languages;
        _suggestionRowsStackPanel = new StackPanel
        {
            Spacing = SuggestionSpacing,
        };
        BindingContext = viewModel;
        Panel cardPanel = CreateCard();
        Button cancelButton = CreateCancelButton();
        AddChild(cardPanel);
        AddChild(cancelButton);
        AddDiscardDialog();
        AddUnderAgeDialog();
        AddEmailInUseDialog();
        AddOutcomeUnknownDialog();
        AddServerFailureDialog();
        viewModel.PropertyChanged += HandleViewModelPropertyChanged;
    }

    public void ReceiveEscapeKey()
    {
        if (_viewModel.CloseOpenDialog())
        {
            return;
        }

        _viewModel.AskToDiscardRegistration();
    }

    private Panel CreateCard()
    {
        var cardPanel = new Panel
        {
            Width = CardWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = CardPaddingBottom,
            HeightUnits = DimensionUnitType.RelativeToChildren,
        };
        cardPanel.Anchor(Gum.Wireframe.Anchor.Top);
        cardPanel.Y = CardMarginTop;
        StackPanel contentStackPanel = CreateCardContent();
        cardPanel.AddChild(contentStackPanel);
        CardSkin.Apply(cardPanel.Visual);
        return cardPanel;
    }

    private StackPanel CreateCardContent()
    {
        var contentStackPanel = new StackPanel
        {
            X = CardPaddingX,
            Y = CardPaddingTop,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Spacing = SectionSpacing,
        };
        StackPanel headerStackPanel = CreateHeader();
        StackPanel stepsStackPanel = CreateSteps();
        NoticeBox noticeBox = CreateNotice();
        StackPanel navigationStackPanel = CreateNavigation();
        contentStackPanel.AddChild(headerStackPanel);
        contentStackPanel.AddChild(stepsStackPanel);
        contentStackPanel.AddChild(noticeBox);
        contentStackPanel.AddChild(navigationStackPanel);
        return contentStackPanel;
    }

    private static StackPanel CreateHeader()
    {
        var headerStackPanel = new StackPanel
        {
            Spacing = HeaderSpacing,
        };
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.RegistrationTitle), TextStyleCatalog.Title);
        Label stepLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(RegistrationViewModel.StepCaption),
            TextStyleCatalog.Tagline);
        headerStackPanel.AddChild(titleLabel);
        headerStackPanel.AddChild(stepLabel);
        return headerStackPanel;
    }

    private StackPanel CreateSteps()
    {
        var stepsStackPanel = new StackPanel();
        StackPanel languageStepStackPanel = CreateLanguageStep();
        StackPanel birthDateStepStackPanel = CreateBirthDateStep();
        StackPanel nicknameStepStackPanel = CreateNicknameStep();
        StackPanel emailStepStackPanel = CreateEmailStep();
        StackPanel passwordStepStackPanel = CreatePasswordStep();
        StackPanel termsStepStackPanel = CreateTermsStep();
        StackPanel reviewStepStackPanel = CreateReviewStep();
        stepsStackPanel.AddChild(languageStepStackPanel);
        stepsStackPanel.AddChild(birthDateStepStackPanel);
        stepsStackPanel.AddChild(nicknameStepStackPanel);
        stepsStackPanel.AddChild(emailStepStackPanel);
        stepsStackPanel.AddChild(passwordStepStackPanel);
        stepsStackPanel.AddChild(termsStepStackPanel);
        stepsStackPanel.AddChild(reviewStepStackPanel);
        return stepsStackPanel;
    }

    private StackPanel CreateLanguageStep()
    {
        var languagePicker = new LanguagePicker(_languages, LanguagePickerWidth, LanguagePickerHeight);
        languagePicker.SetBinding(nameof(LanguagePicker.Items), nameof(RegistrationViewModel.Languages));
        languagePicker.SetBinding(
            nameof(LanguagePicker.SelectedObject),
            nameof(RegistrationViewModel.SelectedLanguage));
        BindEnabledToIdle(languagePicker);
        return CreateStep(
            nameof(RegistrationViewModel.IsLanguageStep),
            nameof(Strings.RegistrationLanguageQuestion),
            languagePicker);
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
        Label questionLabel = CreateWrappedLabel(questionKey, TextStyleCatalog.DialogTitle, ContentWidth);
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

    private static StackPanel CreateBirthDateStep()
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

    private static StackPanel CreateDateParts()
    {
        StackPanel dayStackPanel = CreateDatePartField(
            nameof(Strings.RegistrationDayLabel),
            nameof(RegistrationViewModel.BirthDayOfMonthText),
            DayFieldWidth);
        StackPanel monthStackPanel = CreateDatePartField(
            nameof(Strings.RegistrationMonthLabel),
            nameof(RegistrationViewModel.BirthMonthText),
            MonthFieldWidth);
        StackPanel yearStackPanel = CreateDatePartField(
            nameof(Strings.RegistrationYearLabel),
            nameof(RegistrationViewModel.BirthYearText),
            YearFieldWidth);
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

    private static StackPanel CreateDatePartField(string captionKey, string answerProperty, float width)
    {
        var datePartTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = width,
            Height = FieldHeight,
        };
        datePartTextField.SetBinding(nameof(TextField.Text), answerProperty);
        datePartTextField.SetBinding(nameof(TextField.HasError), nameof(RegistrationViewModel.HasAnswerError));
        BindEnabledToIdle(datePartTextField);
        return CreateFieldGroup(captionKey, datePartTextField);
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
        TextField nicknameTextField = CreateAnswerField(nameof(RegistrationViewModel.Nickname));
        Label invalidLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationNicknameInvalid));
        StackPanel suggestionsStackPanel = CreateSuggestions();
        return CreateStep(
            nameof(RegistrationViewModel.IsNicknameStep),
            nameof(Strings.RegistrationNicknameQuestion),
            hintLabel,
            nicknameTextField,
            invalidLabel,
            suggestionsStackPanel);
    }

    private static TextField CreateAnswerField(string answerProperty)
    {
        var answerTextField = new TextField
        {
            Placeholder = string.Empty,
            Width = ContentWidth,
            Height = FieldHeight,
        };
        answerTextField.SetBinding(nameof(TextField.Text), answerProperty);
        answerTextField.SetBinding(nameof(TextField.HasError), nameof(RegistrationViewModel.HasAnswerError));
        BindEnabledToIdle(answerTextField);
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

    private static StackPanel CreateEmailStep()
    {
        Label hintLabel = CreateWrappedLabel(
            nameof(Strings.RegistrationEmailHint),
            TextStyleCatalog.Hint,
            ContentWidth);
        TextField emailTextField = CreateAnswerField(nameof(RegistrationViewModel.Email));
        Label invalidLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationEmailInvalid));
        return CreateStep(
            nameof(RegistrationViewModel.IsEmailStep),
            nameof(Strings.RegistrationEmailQuestion),
            hintLabel,
            emailTextField,
            invalidLabel);
    }

    private static StackPanel CreatePasswordStep()
    {
        StackPanel passwordStackPanel = CreatePasswordField(
            nameof(Strings.RegistrationPasswordLabel),
            nameof(RegistrationViewModel.Password));
        StackPanel confirmationStackPanel = CreatePasswordField(
            nameof(Strings.RegistrationPasswordConfirmationLabel),
            nameof(RegistrationViewModel.PasswordConfirmation));
        StackPanel rulesStackPanel = CreatePasswordRules();
        return CreateStep(
            nameof(RegistrationViewModel.IsPasswordStep),
            nameof(Strings.RegistrationPasswordQuestion),
            passwordStackPanel,
            confirmationStackPanel,
            rulesStackPanel);
    }

    private static StackPanel CreatePasswordField(string captionKey, string answerProperty)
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
        return CreateFieldGroup(captionKey, answerPasswordField);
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
        ToggleButton acceptToggleButton = CreateAcceptTermsToggleButton();
        Label requiredLabel = CreateInvalidAnswerLabel(nameof(Strings.RegistrationTermsRequired));
        return CreateStep(
            nameof(RegistrationViewModel.IsTermsStep),
            nameof(Strings.RegistrationTermsQuestion),
            termsLabel,
            acceptToggleButton,
            requiredLabel);
    }

    private static ToggleButton CreateAcceptTermsToggleButton()
    {
        var acceptToggleButton = new ToggleButton
        {
            Text = nameof(Strings.RegistrationTermsAccept),
            Width = ContentWidth,
            Height = TermsButtonHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        acceptToggleButton.SetBinding(nameof(ToggleButton.IsChecked), nameof(RegistrationViewModel.HasAcceptedTerms));
        ButtonSkin.CreateAndAttach(acceptToggleButton, ButtonLookCatalog.Secondary);
        BindEnabledToIdle(acceptToggleButton);
        return acceptToggleButton;
    }

    private StackPanel CreateReviewStep()
    {
        StackPanel languageRowStackPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewLanguage),
            nameof(RegistrationViewModel.SelectedLanguageName),
            RegistrationStep.Language);
        StackPanel birthDateRowStackPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewBirthDate),
            nameof(RegistrationViewModel.ReviewedBirthDate),
            RegistrationStep.BirthDate);
        StackPanel nicknameRowStackPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewNickname),
            nameof(RegistrationViewModel.Nickname),
            RegistrationStep.Nickname);
        StackPanel emailRowStackPanel = CreateReviewRow(
            nameof(Strings.RegistrationReviewEmail),
            nameof(RegistrationViewModel.Email),
            RegistrationStep.Email);
        var rowsStackPanel = new StackPanel
        {
            Spacing = ReviewRowSpacing,
        };
        rowsStackPanel.AddChild(languageRowStackPanel);
        rowsStackPanel.AddChild(birthDateRowStackPanel);
        rowsStackPanel.AddChild(nicknameRowStackPanel);
        rowsStackPanel.AddChild(emailRowStackPanel);
        return CreateStep(
            nameof(RegistrationViewModel.IsReviewStep),
            nameof(Strings.RegistrationReviewQuestion),
            rowsStackPanel);
    }

    private StackPanel CreateReviewRow(string captionKey, string answerProperty, RegistrationStep question)
    {
        Label captionLabel = CreateWrappedLabel(captionKey, TextStyleCatalog.FieldLabel, ReviewCaptionWidth);
        Label answerLabel = ViewFactory.CreateBoundUntranslatedLabel(
            answerProperty,
            TextStyleCatalog.FieldText,
            ReviewValueWidth);
        Button changeButton = ViewFactory.CreateButton(
            nameof(Strings.RegistrationChangeButton),
            ChangeButtonWidth,
            ChangeButtonHeight);
        ButtonSkin.CreateAndAttach(changeButton, ButtonLookCatalog.Secondary);
        BindEnabledToIdle(changeButton);
        changeButton.Click += (_, _) => _viewModel.ChangeAnswer(question);
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ReviewColumnSpacing,
        };
        rowStackPanel.AddChild(captionLabel);
        rowStackPanel.AddChild(answerLabel);
        rowStackPanel.AddChild(changeButton);
        return rowStackPanel;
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

    private StackPanel CreateNavigation()
    {
        Button backButton = CreateNavigationButton(nameof(Strings.RegistrationBackButton), ButtonLookCatalog.Secondary);
        backButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.CanGoBack));
        BindEnabledToIdle(backButton);
        backButton.Click += (_, _) => _viewModel.GoBack();
        Button nextButton = CreateNavigationButton(nameof(Strings.RegistrationNextButton), ButtonLookCatalog.Primary);
        nextButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.IsQuestionStep));
        BindEnabledToIdle(nextButton);
        nextButton.Click += (_, _) => _viewModel.GoForward();
        Button createButton = CreateNavigationButton(
            nameof(Strings.RegistrationCreateButton),
            ButtonLookCatalog.Primary);
        createButton.SetBinding(nameof(IsVisible), nameof(RegistrationViewModel.IsReviewStep));
        createButton.SetBinding(nameof(IsEnabled), nameof(RegistrationViewModel.CanCreateAccount));
        createButton.Click += HandleCreateClick;
        var navigationStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = NavigationSpacing,
        };
        navigationStackPanel.AddChild(backButton);
        navigationStackPanel.AddChild(nextButton);
        navigationStackPanel.AddChild(createButton);
        return navigationStackPanel;
    }

    private static Button CreateNavigationButton(string textKey, ButtonLook buttonLook)
    {
        Button button = ViewFactory.CreateButton(textKey, NavigationButtonWidth, NavigationButtonHeight);
        ButtonSkin.CreateAndAttach(button, buttonLook);
        return button;
    }

    private async void HandleCreateClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.CreateAccount();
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
            (_, _) => _viewModel.KeepEditing());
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
            (_, _) => _viewModel.CloseEmailInUseDialog());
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
            (_, _) => _viewModel.CloseServerFailureDialog());
        AddDialog(serverFailureDialogView, _viewModel, nameof(RegistrationViewModel.IsServerFailureDialogOpen));
    }

    private async void HandleRetryClick(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.RetryCreateAccount();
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
            suggestionButton.Click += (_, _) => _viewModel.PickNicknameSuggestion(suggestion);
            _suggestionRowsStackPanel.AddChild(suggestionButton);
        }
    }
}
