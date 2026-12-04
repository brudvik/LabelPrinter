namespace LabelPrinter;

/// <summary>
/// Tables (DataGridView) drawn in the app's colours, light or dark: card-coloured cells with thin lines
/// between rows, quiet column names on the surface colour, the chosen cell softly tinted, dark scroll bars in
/// dark mode, and rows tall enough for the text at any size. Shared by the list window and the job list.
/// </summary>
public static class GridStyle
{
    /// <summary>Styles <paramref name="grid"/>; <paramref name="px"/> turns pixels at 100 % into the window's.</summary>
    public static void Apply(DataGridView grid, Font font, Func<int, int> px)
    {
        grid.Margin = Padding.Empty;
        grid.BorderStyle = BorderStyle.None;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.AllowUserToOrderColumns = false;
        grid.RowHeadersVisible = false;
        grid.BackgroundColor = Theme.Card;
        grid.GridColor = Theme.Border;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        grid.Font = font;
        grid.RowTemplate.Height = font.Height + px(12);
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Card, ForeColor = Theme.Text, SelectionBackColor = Theme.Checked.Blend(Theme.Card),
            SelectionForeColor = Theme.Text, Padding = new Padding(px(6), 0, px(6), 0), Font = font,
        };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.Surface, ForeColor = Theme.TextSecondary, SelectionBackColor = Theme.Surface,
            SelectionForeColor = Theme.TextSecondary, Padding = new Padding(px(6), px(6), px(6), px(6)), Font = font,
        };
        grid.HandleCreated += (_, _) => WindowStyling.DarkScrollBars(grid);
    }
}
