using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Vision.Desktop.Controls;

// Champ date francais : saisie jj/MM/aaaa + calendrier sombre, remplace DatePicker
public partial class DateField : UserControl
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static readonly DependencyProperty SelectedDateProperty = DependencyProperty.Register(
        nameof(SelectedDate), typeof(DateTime?), typeof(DateField),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedDateChanged));

    public static readonly DependencyProperty DisplayTextProperty = DependencyProperty.Register(
        nameof(DisplayText), typeof(string), typeof(DateField),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDisplayTextChanged));

    private bool _updating;

    public DateTime? SelectedDate { get => (DateTime?)GetValue(SelectedDateProperty); set => SetValue(SelectedDateProperty, value); }
    public string DisplayText { get => (string)GetValue(DisplayTextProperty); set => SetValue(DisplayTextProperty, value); }

    public DateField() => InitializeComponent();

    private static void OnSelectedDateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (DateField)d;
        if (field._updating) return;
        field._updating = true;
        field.DisplayText = e.NewValue is DateTime date ? date.ToString("dd/MM/yyyy", Fr) : "";
        field._updating = false;
    }

    private static void OnDisplayTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var field = (DateField)d;
        if (field._updating) return;
        string text = e.NewValue as string ?? "";
        if (string.IsNullOrWhiteSpace(text))
        {
            if (field.SelectedDate is null) return;
            field._updating = true;
            field.SelectedDate = null;
            field._updating = false;
            return;
        }
        if (!DateTime.TryParseExact(text, "dd/MM/yyyy", Fr, DateTimeStyles.None, out var parsed)
            && !DateTime.TryParse(text, Fr, DateTimeStyles.None, out parsed)) return;
        field._updating = true;
        field.SelectedDate = parsed.Date;
        field._updating = false;
    }

    private void OpenCalendar_Click(object sender, RoutedEventArgs e)
    {
        Picker.DisplayDate = SelectedDate ?? DateTime.Today;
        CalendarPopup.IsOpen = true;
    }

    private void Picker_SelectedDatesChanged(object? sender, SelectionChangedEventArgs e) => CalendarPopup.IsOpen = false;

    private void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) CalendarPopup.IsOpen = false;
    }
}
