using System;
using Bastion.Client.Networking.Reports;
using Gum.Mvvm;

namespace Bastion.Client.Screens.Reports;

public sealed class ReportReasonOptionViewModel : ViewModel
{
    public ReportReasonOptionViewModel(ReportedConduct conduct, string titleText, string hintText)
    {
        ArgumentNullException.ThrowIfNull(titleText);
        ArgumentNullException.ThrowIfNull(hintText);

        Conduct = conduct;
        TitleText = titleText;
        HintText = hintText;
    }

    public ReportedConduct Conduct { get; }

    public string TitleText { get; }

    public string HintText { get; }

    public bool IsSelected
    {
        get => Get<bool>();
        set => Set(value);
    }
}
