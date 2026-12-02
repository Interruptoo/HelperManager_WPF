using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HelperManager.Modules.TableInfo.Models;

namespace HelperManager.Modules.TableInfo;

/// <summary>
/// TableInfoView.xaml 의 코드비하인드.
/// 화면 동작은 바인딩으로 처리하고, 여기서는 테이블/컬럼 목록의 복사(Ctrl+C) 형식만 맞춘다.
/// </summary>
public partial class TableInfoView : UserControl
{
    /// <summary>"     , " 다음에 컬럼명을 이 폭만큼 채워서, 주석(--)이 68번째 칸에서 시작하도록 맞춘다.</summary>
    private const int ColNameWidth = 61;

    public TableInfoView()
    {
        InitializeComponent();
    }

    /// <summary>테이블 목록에서 Ctrl+C 하면 선택한 테이블의 TABLE_NAME 만 복사한다.</summary>
    private void TableGrid_Copy(object sender, ExecutedRoutedEventArgs e)
    {
        if (((DataGrid)sender).SelectedItem is TableInfoEntry { TableName: { Length: > 0 } tableName })
        {
            Clipboard.SetText(tableName);
        }

        e.Handled = true;
    }

    /// <summary>
    /// 선택한 컬럼들을 SELECT 절에 바로 붙여넣을 수 있는 형식으로 복사한다. 순서는 화면에 보이는 순서.
    ///   "     , PACK_UNIT_CD                                                 --포장단위코드"
    /// </summary>
    private void ColumnGrid_Copy(object sender, ExecutedRoutedEventArgs e)
    {
        var grid = (DataGrid)sender;
        var lines = grid.SelectedItems
            .OfType<ColumnInfoEntry>()
            .OrderBy(column => grid.Items.IndexOf(column))
            .Select(FormatColumnLine)
            .ToList();

        if (lines.Count > 0)
        {
            Clipboard.SetText(string.Join(Environment.NewLine, lines));
        }

        e.Handled = true;
    }

    private static string FormatColumnLine(ColumnInfoEntry column)
    {
        var line = new StringBuilder("     , ");
        var name = column.ColName ?? string.Empty;

        if (string.IsNullOrWhiteSpace(column.Comments))
        {
            return line.Append(name).ToString();
        }

        // 컬럼명이 폭보다 길어도 주석과 붙지 않게 최소 한 칸은 띄운다.
        line.Append(name.Length < ColNameWidth ? name.PadRight(ColNameWidth) : name + " ");
        return line.Append("--").Append(column.Comments.Trim()).ToString();
    }
}
