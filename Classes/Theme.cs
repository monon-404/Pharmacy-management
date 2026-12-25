using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Classes
{
    // One place for the look of the whole app. Change a colour here and every screen follows.
    public static class Theme
    {
        public static readonly Color Dark = Color.FromArgb(15, 61, 51);
        public static readonly Color Primary = Color.FromArgb(14, 124, 95);
        public static readonly Color Soft = Color.FromArgb(223, 240, 231);
        public static readonly Color Ink = Color.FromArgb(31, 44, 40);
        public static readonly Color Muted = Color.FromArgb(104, 120, 113);
        public static readonly Color Page = Color.FromArgb(251, 247, 239);
        public static readonly Color Danger = Color.FromArgb(200, 50, 70);
        public static readonly Color Amber = Color.FromArgb(190, 100, 10);
        public static readonly Color Green = Color.FromArgb(5, 130, 95);
        public static readonly Color Blue = Color.FromArgb(37, 99, 200);

        public static void Apply(Form form)
        {
            if (form.Name != "SplashForm")
            {
                form.BackColor = form.Name == "LoginForm" ? Color.White : Page;
                form.ForeColor = Ink;
                Style(form);
                // Dashboards lay themselves out. Other windows go back to their designed size.
                if (!form.Name.EndsWith("Dashboard"))
                {
                    RestoreDesignSize(form);
                    FillWhenResized(form);
                    bool beforeSignIn = form.Name == "LoginForm" || form.Name == "RegisterForm" || form.Name == "ForgotForm";
                    if (Palette.Dim && Palette.Current != null && !beforeSignIn)
                    {
                        form.BackColor = Palette.Current.Page;
                        form.ForeColor = Palette.Current.Ink;
                        Darken(form, Palette.Current);
                    }
                }
            }
            if (form.Name.EndsWith("Dashboard")) Dashboard.Build(form);
        }

        // The screens were designed for 8 x 16 font units. A smaller default font shrinks them,
        // which cuts off button text and table columns.
        private static void RestoreDesignSize(Form form)
        {
            SizeF now = form.CurrentAutoScaleDimensions;
            if (now.Width <= 0 || now.Height <= 0) return;
            form.Scale(new SizeF(Math.Max(1f, 8f / now.Width), Math.Max(1f, 16f / now.Height)));
        }

        private static void Style(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if ((c.Tag as string) == "brand") continue;

                // Controls that never had a font of their own get the app font.
                if (c.Font.Name == "Microsoft Sans Serif")
                    c.Font = new Font("Segoe UI", 9F, c.Font.Style);

                if (c is Button) StyleButton((Button)c);
                else if (c is DataGridView) StyleGrid((DataGridView)c);
                else if (c is LinkLabel) ((LinkLabel)c).LinkColor = Primary;
                else if (c is Label)
                {
                    c.ForeColor = Recolour(c.ForeColor);
                    // Grow labels that are too short for their text, so nothing gets cut off.
                    if (!((Label)c).AutoSize && c.Height < c.Font.Height + 4) c.Height = c.Font.Height + 4;
                }
                else if (c is TextBox) ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
                else if (c is Panel && IsAccentStrip(c)) { c.BackColor = Recolour(c.BackColor); c.Width = 5; }

                Style(c);
            }
        }

        // Tables and previews grow with the window. Everything after them moves along, so nothing overlaps.
        private static void FillWhenResized(Form form)
        {
            if (!HasGrower(form))
            {
                form.MaximizeBox = false;
                return;
            }
            Action<Size> arrange = Remember(form);
            form.Resize += (s, e) =>
            {
                if (form.WindowState != FormWindowState.Minimized) arrange(form.ClientSize);
            };
        }

        private static bool IsGrower(Control c)
        {
            return c is DataGridView || c is PrintPreviewControl || (c is PictureBox && c.Width >= 150)
                || (c is Panel && HasGrower(c));
        }

        private static bool HasGrower(Control parent)
        {
            foreach (Control c in parent.Controls)
                if (IsGrower(c)) return true;
            return false;
        }

        // Stores the designed layout and returns what re-arranges it for a new size.
        private static Action<Size> Remember(Control parent)
        {
            Size design = parent.ClientSize;
            var items = new List<Tuple<Control, Rectangle, bool, Action<Size>>>();
            var across = new List<Point>();
            var down = new List<Point>();
            foreach (Control c in parent.Controls)
            {
                bool grows = IsGrower(c);
                Rectangle r = c.Bounds;
                if (grows)
                {
                    across.Add(new Point(r.Left, r.Right));
                    down.Add(new Point(r.Top, r.Bottom));
                }
                Action<Size> inside = c is Panel && grows ? Remember(c) : null;
                items.Add(Tuple.Create(c, r, grows, inside));
            }
            List<Point> columns = Merge(across), rows = Merge(down);

            return size =>
            {
                int wider = Math.Max(0, size.Width - design.Width), taller = Math.Max(0, size.Height - design.Height);
                foreach (var item in items)
                {
                    Rectangle r = item.Item2;
                    int left = r.Left + Shift(columns, r.Left, wider), top = r.Top + Shift(rows, r.Top, taller);
                    int width = r.Width, height = r.Height;
                    if (item.Item3)
                    {
                        width = r.Right + Shift(columns, r.Right, wider) - left;
                        height = r.Bottom + Shift(rows, r.Bottom, taller) - top;
                    }
                    item.Item1.Bounds = new Rectangle(left, top, width, height);
                    if (item.Item4 != null) item.Item4(item.Item1.ClientSize);
                }
            };
        }

        // Joins overlapping (start, end) ranges.
        private static List<Point> Merge(List<Point> ranges)
        {
            ranges.Sort((a, b) => a.X.CompareTo(b.X));
            var merged = new List<Point>();
            foreach (Point r in ranges)
            {
                int last = merged.Count - 1;
                if (last >= 0 && r.X <= merged[last].Y)
                    merged[last] = new Point(merged[last].X, Math.Max(merged[last].Y, r.Y));
                else
                    merged.Add(r);
            }
            return merged;
        }

        // The share of the extra space used up by the ranges that end at or before this position.
        private static int Shift(List<Point> ranges, int position, int extra)
        {
            int total = 0, before = 0;
            foreach (Point r in ranges)
            {
                total += r.Y - r.X;
                if (r.Y <= position) before += r.Y - r.X;
            }
            return total == 0 ? 0 : (int)((long)extra * before / total);
        }

        private static void Darken(Control parent, Palette p)
        {
            foreach (Control c in parent.Controls)
            {
                // The receipt preview stays white, like paper.
                if ((c.Tag as string) == "brand" || c is PrintPreviewControl) continue;

                bool light = c.BackColor.A > 0 && c.BackColor.GetBrightness() > 0.5f;

                if (c is LinkLabel) ((LinkLabel)c).LinkColor = p.Strong;
                else if (c is Label)
                {
                    Color f = c.ForeColor;
                    if (f == Muted) c.ForeColor = p.Muted;
                    else if (f == Primary || f == Blue || f == Green) c.ForeColor = p.Strong;
                    else if (f == Danger) c.ForeColor = Color.FromArgb(255, 125, 140);
                    else if (f == Amber) c.ForeColor = Color.FromArgb(255, 185, 95);
                    else if (f.GetBrightness() < 0.5f) c.ForeColor = p.Ink;
                    if (light) c.BackColor = Color.Transparent;
                }
                else if (c is TextBoxBase || c is ComboBox || c is NumericUpDown || c is ListBox)
                {
                    c.BackColor = p.Soft;
                    c.ForeColor = p.Ink;
                    if (c is ComboBox) ((ComboBox)c).FlatStyle = FlatStyle.Flat;
                }
                else if (c is CheckBox || c is RadioButton || c is GroupBox) c.ForeColor = p.Ink;
                else if (c is Button)
                {
                    if (c.BackColor.ToArgb() == Color.White.ToArgb()) Paint((Button)c, p.Card, p.Ink, p.Line);
                }
                else if (c is DataGridView) DarkGrid((DataGridView)c, p);
                else if ((c is Panel || c is PictureBox) && light) c.BackColor = p.Card;

                if (!(c is NumericUpDown || c is DataGridView)) Darken(c, p);
            }
        }

        private static void DarkGrid(DataGridView g, Palette p)
        {
            g.BackgroundColor = g.DefaultCellStyle.BackColor = g.AlternatingRowsDefaultCellStyle.BackColor = p.Card;
            g.DefaultCellStyle.ForeColor = g.DefaultCellStyle.SelectionForeColor = p.Ink;
            g.DefaultCellStyle.SelectionBackColor = p.Soft;
            g.ColumnHeadersDefaultCellStyle.BackColor = g.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.Soft;
            g.ColumnHeadersDefaultCellStyle.ForeColor = p.Ink;
            g.GridColor = p.Line;
        }

        // Screens highlight rows with pale colours. In dark mode, tone those down so the text stays readable.
        private static void ReadableInDarkMode(object sender, DataGridViewCellFormattingEventArgs e)
        {
            Palette p = Palette.Current;
            if (!Palette.Dim || p == null) return;

            Color back = e.CellStyle.BackColor;
            if (back.GetBrightness() > 0.5f)
                e.CellStyle.BackColor = Color.FromArgb(
                    (back.R * 3 + p.Card.R * 7) / 10, (back.G * 3 + p.Card.G * 7) / 10, (back.B * 3 + p.Card.B * 7) / 10);
            if (e.CellStyle.ForeColor.GetBrightness() <= 0.55f)
                e.CellStyle.ForeColor = e.CellStyle.ForeColor == Color.Gray ? p.Muted : p.Ink;
            e.CellStyle.SelectionBackColor = p.Soft;
            e.CellStyle.SelectionForeColor = p.Ink;
        }

        private static bool IsAccentStrip(Control c)
        {
            return c.Width <= 15 && c.Height >= 60;
        }

        private static Color Recolour(Color old)
        {
            if (old == Color.Teal) return Primary;
            if (old == Color.DarkViolet) return Primary;
            if (old == Color.OrangeRed) return Amber;
            if (old == Color.Red) return Danger;
            if (old == Color.Blue) return Blue;
            if (old == Color.Gray) return Muted;
            if (old == Color.White || old == Color.Transparent) return Ink;
            return old;
        }

        private static void StyleButton(Button b)
        {
            string t = b.Text.ToLowerInvariant();
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            if (b.Height < 30) b.Height = 30;
            b.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);

            if (t.Contains("delete") || t.Contains("remove") || t.Contains("reject") || t.Contains("cancel request"))
                Paint(b, Danger, Color.White, Danger);
            else if (t.Contains("clear") || t.Contains("back") || t.Contains("close") || t.Contains("cancel")
                     || t.Contains("browse") || t.Contains("activate"))
                Paint(b, Color.White, Ink, Color.FromArgb(214, 205, 186));
            else
                Paint(b, Primary, Color.White, Primary);
        }

        private static void Paint(Button b, Color back, Color fore, Color border)
        {
            b.BackColor = back;
            b.ForeColor = fore;
            b.FlatAppearance.BorderColor = border;
            b.FlatAppearance.BorderSize = 1;
        }

        private static void StyleGrid(DataGridView g)
        {
            g.CellFormatting += ReadableInDarkMode;
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Color.FromArgb(234, 228, 214);
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowHeadersVisible = false;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 34;
            g.RowTemplate.Height = 28;
            g.ColumnHeadersDefaultCellStyle.BackColor = Soft;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Dark;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Soft;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            g.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            g.DefaultCellStyle.ForeColor = Ink;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(180, 224, 205);
            g.DefaultCellStyle.SelectionForeColor = Ink;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(253, 251, 246);
        }
    }
}
