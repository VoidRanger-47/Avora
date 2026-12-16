using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinPersonalization.App.Controls;

public sealed partial class PhaseStatusBanner : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(PhaseStatusBanner), new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty PhaseLabelProperty =
        DependencyProperty.Register(nameof(PhaseLabel), typeof(string), typeof(PhaseStatusBanner), new PropertyMetadata("Phase 1", OnTextChanged));

    public static readonly DependencyProperty DescriptionProperty =
        DependencyProperty.Register(nameof(Description), typeof(string), typeof(PhaseStatusBanner), new PropertyMetadata(string.Empty, OnTextChanged));

    public PhaseStatusBanner()
    {
        InitializeComponent();
        Loaded += (_, _) => SyncText();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string PhaseLabel
    {
        get => (string)GetValue(PhaseLabelProperty);
        set => SetValue(PhaseLabelProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PhaseStatusBanner banner)
        {
            banner.SyncText();
        }
    }

    private void SyncText()
    {
        TitleText.Text = Title;
        PhaseBadgeText.Text = PhaseLabel;
        DescriptionText.Text = Description;
    }
}
