using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using OtimizadorJogos.Core;

namespace OtimizadorJogos.App;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();
}

public sealed class InverterBool : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value is bool b ? !b : value;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => value is bool b ? !b : value;
}

public sealed class SituacaoParaCor : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value switch
    {
        Situacao.Ok => new SolidColorBrush(Color.FromRgb(0x4C, 0xC3, 0x6B)),
        Situacao.Atencao => new SolidColorBrush(Color.FromRgb(0xF2, 0xB1, 0x34)),
        _ => new SolidColorBrush(Color.FromRgb(0x8A, 0x90, 0x9C)),
    };
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class SituacaoParaIcone : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value switch
    {
        Situacao.Ok => "✔",
        Situacao.Atencao => "!",
        _ => "?",
    };
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class TooltipItem : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        if (value is not OtimizadorJogos.Core.ViewModels.ItemAjusteViewModel i) return "";
        return i.Ajuste.Descricao + (string.IsNullOrWhiteSpace(i.Aviso) ? "" : "\n\nAviso: " + i.Aviso);
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
