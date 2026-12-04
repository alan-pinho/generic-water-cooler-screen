namespace Gwcd.Manager.Ui;

/// <summary>Controles com o visual do app, usados pela janela principal e pelas configurações.</summary>
internal static class Widgets
{
    public static Label SectionLabel(string text, int top = 0) => new()
    {
        Text = text, Font = Theme.Font(9, FontStyle.Bold), ForeColor = Theme.TextMuted,
        AutoSize = true, Margin = new Padding(0, top, 0, 4),
    };

    public static Label FieldLabel(string text) => new()
    {
        Text = text, ForeColor = Theme.Text, AutoSize = true, Margin = new Padding(0, 10, 0, 4),
    };

    public static Label HintLabel(string text, int width) => new()
    {
        Text = text, ForeColor = Theme.TextMuted, AutoSize = true, MaximumSize = new Size(width, 0),
        Margin = new Padding(0, 4, 0, 0),
    };

    public static void StyleCombo(ComboBox combo, IEnumerable<string> items, int width = 270)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.FlatStyle = FlatStyle.Flat;
        combo.BackColor = Theme.Panel;
        combo.ForeColor = Theme.Text;
        combo.Width = width;
        combo.Items.AddRange(items.Cast<object>().ToArray());
    }

    public static void StyleButton(Button b, string text, bool primary)
    {
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.Border;
        b.FlatAppearance.BorderSize = 1;
        b.BackColor = primary ? Theme.Accent : Theme.Panel;
        b.ForeColor = primary ? Color.Black : Theme.Text;
        b.Font = Theme.Font(10, FontStyle.Bold);
        b.Height = 38;
        b.Width = 180;
        b.Cursor = Cursors.Hand;
    }

    /// <summary>
    /// Destaca um botão secundário como "aberto agora" (borda e texto na cor de destaque), para
    /// mostrar em que página o usuário está sem precisar desativá-lo.
    /// </summary>
    public static void SetActive(Button b, bool active)
    {
        b.FlatAppearance.BorderColor = active ? Theme.Accent : Theme.Border;
        b.ForeColor = active ? Theme.Accent : Theme.Text;
        b.BackColor = active ? Theme.PanelHover : Theme.Panel;
    }
}
