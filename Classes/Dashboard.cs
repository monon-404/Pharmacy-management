using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace PharmacyManagement.Classes
{
    // Each role has its own colours. To change one dashboard, edit only its line below.
    public class Palette
    {
        public readonly Color Dark, Primary, Accent, Button, ButtonHover, Date;
        public readonly Color[] Blocks;
        readonly Color soft, page, line;

        // Dark mode is shared by all dashboards and lasts until the app is closed.
        public static bool Dim;
        // Colours of the signed-in role, used by the windows opened from its dashboard.
        public static Palette Current;
        // Night colours per role: header, page, card, soft, border, icons and totals
        Color Night(int i)
        {
            string set = Dark == Admin.Dark ? "#0B0C1E #111228 #1B1D3A #2A2D55 #383C6E #9DA2FF"
                : Dark == Cashier.Dark ? "#17060F #210A17 #331223 #4A1C34 #612845 #FF7FAE"
                : Dark == Customer.Dark ? "#03131F #07202F #0D3046 #144563 #1D5A80 #5CCBFF"
                : "#061712 #0B1F19 #122E25 #1C4337 #27594A #4FE0B0";
            return ColorTranslator.FromHtml(set.Split(' ')[i]);
        }

        public Color Head { get { return Dim ? Night(0) : Dark; } }
        public Color Page { get { return Dim ? Night(1) : page; } }
        public Color Card { get { return Dim ? Night(2) : Color.White; } }
        public Color Soft { get { return Dim ? Night(3) : soft; } }
        public Color Line { get { return Dim ? Night(4) : line; } }
        public Color Strong { get { return Dim ? Night(5) : Primary; } }
        public Color Ink { get { return Dim ? Color.FromArgb(241, 243, 244) : Theme.Ink; } }
        public Color Muted { get { return Dim ? Color.FromArgb(170, 180, 190) : Theme.Muted; } }

        // Order: header, primary, soft, page, accent, header button, hover, border, date, 4 stat blocks
        Palette(params string[] hex)
        {
            Color[] c = hex.Select(h => ColorTranslator.FromHtml(h)).ToArray();
            Dark = c[0]; Primary = c[1]; soft = c[2]; page = c[3]; Accent = c[4];
            Button = c[5]; ButtonHover = c[6]; line = c[7]; Date = c[8];
            Blocks = c.Skip(9).ToArray();
        }

        public static readonly Palette Admin = new Palette(
            "#1E2150", "#474BC2", "#E7E8FA", "#F5F5FB", "#E5533D", "#31356E", "#454A8C", "#E0E1F0", "#FFD27A", "#474BC2", "#B8437A", "#A86E00", "#2B6E8F");
        public static readonly Palette Pharmacist = new Palette(
            "#0F3D33", "#0E7C5F", "#DFF0E7", "#FBF7EF", "#FF6B4A", "#205448", "#2E6659", "#EAE4D6", "#FFCEA0", "#0E7C5F", "#E8583C", "#C4820A", "#26627A");
        public static readonly Palette Cashier = new Palette(
            "#4A1430", "#AD2A5C", "#F9E2EB", "#FCF5F7", "#F0701F", "#6B2448", "#853059", "#EFDDE4", "#FFC48F", "#AD2A5C", "#D35F12", "#6E3A8C", "#8A5A44");
        public static readonly Palette Customer = new Palette(
            "#0A4368", "#0875AD", "#DFF0FA", "#F3F9FD", "#FF6F61", "#145A85", "#1F6F9F", "#D8E8F2", "#BFE6FF", "#0875AD", "#0B8A8F", "#5B62C4", "#3D5A80");

        public static Palette For(string formName)
        {
            if (formName.StartsWith("Admin")) return Admin;
            if (formName.StartsWith("Cashier")) return Cashier;
            if (formName.StartsWith("Customer")) return Customer;
            return Pharmacist;
        }
    }

    // Rebuilds the four dashboards: header bar, action tiles, colour stat blocks, sales trend and table.
    // The original labels, buttons and grid are kept, so the dashboard code does not change.
    public static class Dashboard
    {
        const int Edge = 24, Gap = 16;
        public static void Build(Form form)
        {
            form.SuspendLayout();
            Palette pal = Palette.For(form.Name);
            Palette.Current = pal;
            form.BackColor = pal.Page;
            form.ClientSize = new Size(1100, 690);
            form.MinimumSize = form.Size;
            form.StartPosition = FormStartPosition.CenterScreen;

            var all = form.Controls.Cast<Control>().ToList();
            var menu = all.OfType<Button>().Where(b => b.Left <= 2 && b.Width >= 150).OrderBy(b => b.Top).ToList();
            var cards = all.OfType<Panel>().Where(p => p.Controls.OfType<Label>().Count() >= 2).OrderBy(p => p.Left).ToList();
            var grid = all.OfType<DataGridView>().FirstOrDefault();
            var welcome = all.OfType<Label>().FirstOrDefault(l => l.Name == "lblWelcome");
            var heading = all.OfType<Label>().FirstOrDefault(l => l.Name == "label8");
            foreach (Control c in all)
                if (c is Label || c is Panel) c.Visible = false;

            var header = new Header(pal) { Bounds = new Rectangle(0, 0, form.ClientSize.Width, 92), Anchor = Wide() };
            if (welcome != null)
            {
                header.Title = welcome.Text;
                welcome.TextChanged += (s, e) => { header.Title = welcome.Text; header.Invalidate(); };
            }
            form.Controls.Add(header);

            var tiles = new List<Button>();
            foreach (Button b in menu)
            {
                bool refresh = b.Text == "Dashboard", logout = b.Text == "Logout";
                if (refresh || logout)
                {
                    form.Controls.Remove(b);
                    header.Controls.Add(b);
                    b.Bounds = new Rectangle(header.Width - (logout ? 134 : 258), 27, 110, 38);
                    b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                    Draw(b, logout ? "Logout" : "Refresh", true, pal);
                }
                else
                {
                    tiles.Add(b);
                    Draw(b, b.Text, false, pal);
                }
            }

            var stats = new List<StatCard>();
            for (int i = 0; i < cards.Count; i++)
            {
                var labels = cards[i].Controls.OfType<Label>().OrderByDescending(l => l.Font.Size).ToList();
                Label value = labels.First(), caption = labels.Last();
                string text = caption.Text == "Today Orders" ? "My Orders" : caption.Text;
                var card = new StatCard(pal) { Caption = text, Value = value.Text, Accent = pal.Blocks[i % pal.Blocks.Length] };
                value.TextChanged += (s, e) => { card.Value = value.Text; card.Invalidate(); };
                stats.Add(card);
                form.Controls.Add(card);
            }

            bool hasChart = form.Name == "AdminDashboard" || form.Name == "CashierDashboard";
            const int top = 362, chartWidth = 390;
            int height = form.ClientSize.Height - top - Edge;
            var table = new Card(pal) { Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            table.Title = heading != null ? heading.Text : "Recent activity";
            int x = hasChart ? Edge + chartWidth + Gap : Edge;
            table.Bounds = new Rectangle(x, top, form.ClientSize.Width - x - Edge, height);
            if (grid != null)
            {
                form.Controls.Remove(grid);
                grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                grid.Bounds = new Rectangle(14, 50, table.Width - 28, table.Height - 64);
                table.Controls.Add(grid);
            }
            form.Controls.Add(table);

            if (hasChart)
            {
                var chart = new SalesChart(pal) { Mine = form.Name == "CashierDashboard" };
                chart.Title = chart.Mine ? "My sales, last 7 days" : "Sales, last 7 days";
                chart.Bounds = new Rectangle(Edge, top, chartWidth, height);
                chart.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
                form.Controls.Add(chart);
                form.Load += (s, e) => chart.Reload();
                form.Activated += (s, e) => chart.Reload();
            }

            var mode = new Button { Bounds = new Rectangle(header.Width - 314, 27, 44, 38), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            header.Controls.Add(mode);
            Draw(mode, "", true, pal);
            mode.Paint += (s, e) => SunOrMoon(e.Graphics, mode.ClientSize);

            Action paint = () =>
            {
                mode.AccessibleName = Palette.Dim ? "Light mode" : "Dark mode";
                form.BackColor = pal.Page;
                header.BackColor = pal.Head;
                foreach (Surface surface in form.Controls.OfType<Surface>())
                    if (surface != header) surface.BackColor = pal.Page;
                if (grid != null) PaintGrid(grid, pal);
                form.Invalidate(true);
            };
            mode.Click += (s, e) => { Palette.Dim = !Palette.Dim; paint(); };
            form.Activated += (s, e) => paint();
            paint();

            EventHandler place = (s, e) =>
            {
                int room = form.ClientSize.Width - Edge * 2;
                Row(tiles, Math.Min(240, (room - Gap * (tiles.Count - 1)) / Math.Max(1, tiles.Count)), 110, 112);
                Row(stats, (room - Gap * (stats.Count - 1)) / Math.Max(1, stats.Count), 238, 108);
            };
            place(null, null);
            form.Resize += place;
            form.ResumeLayout();
        }

        // Moon in light mode, sun in dark mode: it shows what a click will switch to.
        static void SunOrMoon(Graphics g, Size size)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = size.Width / 2f, y = size.Height / 2f;
            using (var white = new SolidBrush(Color.White))
            {
                if (Palette.Dim)
                {
                    g.FillEllipse(white, x - 5, y - 5, 10, 10);
                    using (var ray = new Pen(Color.White, 2F))
                        for (int i = 0; i < 8; i++)
                        {
                            float dx = (float)Math.Cos(i * Math.PI / 4), dy = (float)Math.Sin(i * Math.PI / 4);
                            g.DrawLine(ray, x + dx * 7.5f, y + dy * 7.5f, x + dx * 10.5f, y + dy * 10.5f);
                        }
                }
                else
                {
                    using (var full = new GraphicsPath())
                    using (var bite = new GraphicsPath())
                    {
                        full.AddEllipse(x - 9, y - 9, 18, 18);
                        bite.AddEllipse(x - 3, y - 12, 17, 17);
                        using (var moon = new Region(full))
                        {
                            moon.Exclude(bite);
                            g.FillRegion(white, moon);
                        }
                    }
                }
            }
        }

        static void PaintGrid(DataGridView g, Palette pal)
        {
            g.BackgroundColor = g.DefaultCellStyle.BackColor = pal.Card;
            g.AlternatingRowsDefaultCellStyle.BackColor = Palette.Dim ? pal.Card : pal.Page;
            g.DefaultCellStyle.ForeColor = g.DefaultCellStyle.SelectionForeColor = pal.Ink;
            g.ColumnHeadersDefaultCellStyle.BackColor = g.ColumnHeadersDefaultCellStyle.SelectionBackColor = pal.Soft;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Palette.Dim ? pal.Ink : pal.Dark;
            g.DefaultCellStyle.SelectionBackColor = pal.Soft;
            g.GridColor = pal.Line;
        }

        static void Row<T>(List<T> items, int width, int y, int height) where T : Control
        {
            for (int i = 0; i < items.Count; i++)
            {
                items[i].Bounds = new Rectangle(Edge + i * (width + Gap), y, width, height);
                items[i].Invalidate();
            }
        }

        static AnchorStyles Wide() { return AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; }

        // Draws a menu button either as a header pill or as a large action tile.
        static void Draw(Button button, string text, bool pill, Palette pal)
        {
            bool hover = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.MouseEnter += (s, e) => { hover = true; button.Invalidate(); };
            button.MouseLeave += (s, e) => { hover = false; button.Invalidate(); };
            button.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(pill ? pal.Head : pal.Page);
                var r = new Rectangle(0, 0, button.Width - 1, button.Height - 1);
                Color back = pill
                    ? (text == "Logout" ? pal.Accent : hover ? pal.ButtonHover : pal.Button)
                    : (hover ? pal.Soft : pal.Card);
                using (var fill = new SolidBrush(back))
                using (var path = Round(r, pill ? r.Height / 2 : 20))
                {
                    g.FillPath(fill, path);
                    if (!pill)
                        using (var line = new Pen(hover ? pal.Strong : pal.Line, 1.5F))
                            g.DrawPath(line, path);
                }
                using (var font = new Font("Segoe UI", pill ? 9.5F : 9.75F, FontStyle.Bold))
                {
                    if (pill)
                        TextRenderer.DrawText(g, text == "" ? button.Text : text, font, r, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    else
                    {
                        int cx = button.Width / 2;
                        using (var circle = new SolidBrush(hover ? pal.Card : pal.Soft))
                            g.FillEllipse(circle, cx - 26, 14, 52, 52);
                        Icons.Draw(g, text, new Rectangle(cx - 13, 27, 26, 26), pal.Strong);
                        TextRenderer.DrawText(g, text, font, new Rectangle(4, 74, button.Width - 8, button.Height - 78), pal.Ink,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
                    }
                }
            };
        }

        internal static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // Base class for the custom drawn blocks.
    public class Surface : Panel
    {
        protected readonly Palette P;

        public Surface(Palette palette)
        {
            P = palette;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = P.Page;
            Tag = "brand";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            base.OnPaint(e);
        }
    }

    public class Header : Surface
    {
        public string Title = "";

        public Header(Palette p) : base(p) { BackColor = p.Dark; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            using (var coral = new SolidBrush(P.Accent))
                g.FillEllipse(coral, 24, 22, 48, 48);
            using (var white = new SolidBrush(Color.White))
            {
                g.FillRectangle(white, 43, 33, 10, 26);
                g.FillRectangle(white, 35, 41, 26, 10);
            }
            using (var f = new Font("Segoe UI", 16F, FontStyle.Bold))
                TextRenderer.DrawText(g, "9RT Pharmacy", f, new Point(82, 30), Color.White);

            int hour = DateTime.Now.Hour;
            string hello = hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";
            string name = Title.StartsWith("Welcome, ") ? Title.Substring(9) : "";
            using (var line = new Pen(Color.FromArgb(60, 255, 255, 255)))
                g.DrawLine(line, 292, 24, 292, 68);
            using (var f = new Font("Segoe UI", 12F, FontStyle.Bold))
                TextRenderer.DrawText(g, name == "" ? hello : hello + ", " + name, f,
                    new Rectangle(310, 23, Width - 730, 26), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            using (var f = new Font("Segoe UI", 9F))
                TextRenderer.DrawText(g, DateTime.Now.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture), f,
                    new Point(311, 50), P.Date);
        }
    }

    public class Card : Surface
    {
        public string Title = "";

        public Card(Palette p) : base(p) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var path = Dashboard.Round(new Rectangle(0, 0, Width - 1, Height - 1), 18))
            using (var white = new SolidBrush(P.Card))
            using (var line = new Pen(P.Line, 1.5F))
            {
                e.Graphics.FillPath(white, path);
                e.Graphics.DrawPath(line, path);
            }
            using (var f = new Font("Segoe UI", 11F, FontStyle.Bold))
                TextRenderer.DrawText(e.Graphics, Title, f, new Point(16, 16), P.Ink);
        }
    }

    public class StatCard : Surface
    {
        public string Caption = "", Value = "";
        public Color Accent;

        public StatCard(Palette p) : base(p) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            using (var path = Dashboard.Round(new Rectangle(0, 0, Width - 1, Height - 1), 20))
            {
                Color back = Palette.Dim
                    ? Color.FromArgb((Accent.R + P.Card.R * 2) / 3, (Accent.G + P.Card.G * 2) / 3, (Accent.B + P.Card.B * 2) / 3)
                    : Accent;
                using (var fill = new SolidBrush(back)) g.FillPath(fill, path);
                if (Palette.Dim)
                    using (var rim = new Pen(Accent, 2F)) g.DrawPath(rim, path);
                g.SetClip(path);
                using (var ring = new Pen(Color.FromArgb(34, 255, 255, 255), 18F))
                    g.DrawEllipse(ring, Width - 76, 30, 110, 110);
                g.ResetClip();
            }
            Icons.Draw(g, Caption, new Rectangle(Width - 42, 18, 22, 22), Color.White);
            // Text on a solid block is drawn with GDI+ so that it blends with the block colour.
            using (var white = new SolidBrush(Color.White))
            using (var small = new Font("Segoe UI", 9.5F, FontStyle.Bold))
            using (var big = new Font("Segoe UI", 24F, FontStyle.Bold))
            {
                g.DrawString(Caption, small, white, 16, 16);
                g.DrawString(Value, big, white, 13, 48);
            }
        }
    }

    public class SalesChart : Card
    {
        public bool Mine;

        public SalesChart(Palette p) : base(p) { }

        decimal[] totals = new decimal[7];
        public void Reload()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                using (var cmd = new SqlCommand(
                    @"SELECT DATEDIFF(DAY, s.SalesDate, GETDATE()), SUM(si.Quantity * si.UnitPrice)
                      FROM Sales s JOIN SalesItems si ON si.SaleID = s.SaleID
                      WHERE s.SalesDate >= DATEADD(DAY, -6, CAST(GETDATE() AS DATE))
                        AND (@me = 0 OR s.StaffID = @me)
                      GROUP BY DATEDIFF(DAY, s.SalesDate, GETDATE())", con))
                {
                    cmd.Parameters.AddWithValue("@me", Mine ? Session.StaffID : 0);
                    con.Open();
                    var fresh = new decimal[7];
                    using (SqlDataReader rd = cmd.ExecuteReader())
                        while (rd.Read())
                        {
                            int ago = rd.GetInt32(0);
                            if (ago >= 0 && ago < 7) fresh[6 - ago] = rd.GetDecimal(1);
                        }
                    totals = fresh;
                    Invalidate();
                }
            }
            catch
            {
                // The dashboard already reports database errors; the chart just stays empty.
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            decimal max = totals.Max();
            int bottom = Height - 40, top = 100;
            float step = (Width - 56) / 6f;
            using (var big = new Font("Segoe UI", 17F, FontStyle.Bold))
                TextRenderer.DrawText(g, totals.Sum().ToString("N2"), big, new Point(14, 44), P.Strong);

            var points = new PointF[7];
            for (int i = 0; i < 7; i++)
                points[i] = new PointF(28 + i * step, max > 0 ? bottom - (bottom - top) * (float)(totals[i] / max) : bottom);

            using (var grid = new Pen(P.Line) { DashStyle = DashStyle.Dash })
                for (int i = 0; i < 4; i++)
                    g.DrawLine(grid, 20, top + i * (bottom - top) / 3, Width - 20, top + i * (bottom - top) / 3);

            using (var area = new GraphicsPath())
            {
                area.AddLines(points);
                area.AddLine(points[6], new PointF(points[6].X, bottom));
                area.AddLine(new PointF(points[6].X, bottom), new PointF(points[0].X, bottom));
                using (var shade = new SolidBrush(Color.FromArgb(40, P.Accent)))
                    g.FillPath(shade, area);
            }
            using (var line = new Pen(P.Accent, 3F) { LineJoin = LineJoin.Round })
                g.DrawLines(line, points);

            using (var small = new Font("Segoe UI", 8F))
                for (int i = 0; i < 7; i++)
                {
                    using (var dot = new SolidBrush(i == 6 ? P.Accent : P.Card))
                        g.FillEllipse(dot, points[i].X - 5, points[i].Y - 5, 10, 10);
                    using (var ring = new Pen(P.Accent, 2F))
                        g.DrawEllipse(ring, points[i].X - 5, points[i].Y - 5, 10, 10);
                    TextRenderer.DrawText(g, DateTime.Today.AddDays(i - 6).ToString("ddd", CultureInfo.InvariantCulture), small,
                        new Rectangle((int)points[i].X - 22, bottom + 10, 44, 18), P.Muted, TextFormatFlags.HorizontalCenter);
                }
        }
    }

    // Small line icons, chosen from the words on the button or card.
    static class Icons
    {
        public static void Draw(Graphics g, string name, Rectangle r, Color color)
        {
            string n = name.ToLowerInvariant();
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 20f, r.Height / 20f);
            using (var p = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (n == "dashboard")
                {
                    foreach (int x in new[] { 2, 11 })
                        foreach (int y in new[] { 2, 11 }) g.DrawRectangle(p, x, y, 7, 7);
                }
                else if (n.Contains("user"))
                {
                    g.DrawEllipse(p, 6, 2, 8, 8);
                    g.DrawArc(p, 2, 11, 16, 14, 180, 180);
                }
                else if (n.Contains("password"))
                {
                    g.DrawRectangle(p, 4, 9, 12, 9);
                    g.DrawArc(p, 6, 2, 8, 11, 180, 180);
                }
                else if (n == "logout")
                {
                    g.DrawLines(p, new[] { new Point(9, 3), new Point(3, 3), new Point(3, 17), new Point(9, 17) });
                    g.DrawLine(p, 8, 10, 18, 10);
                    g.DrawLines(p, new[] { new Point(14, 6), new Point(18, 10), new Point(14, 14) });
                }
                else if (n.Contains("prescription"))
                {
                    g.DrawRectangle(p, 4, 2, 12, 16);
                    g.DrawLine(p, 7, 7, 13, 7); g.DrawLine(p, 7, 11, 13, 11); g.DrawLine(p, 7, 14, 10, 14);
                }
                else if (n.Contains("medicine"))
                {
                    g.TranslateTransform(10, 10); g.RotateTransform(-45);
                    using (var pill = Dashboard.Round(new Rectangle(-10, -4, 20, 8), 4)) g.DrawPath(p, pill);
                    g.DrawLine(p, 0, -4, 0, 4);
                }
                else if (n.Contains("stock") || n.Contains("suppli") || n.Contains("receipt"))
                {
                    g.DrawRectangle(p, 3, 6, 14, 12);
                    g.DrawLines(p, new[] { new Point(3, 6), new Point(6, 2), new Point(14, 2), new Point(17, 6) });
                    g.DrawLine(p, 8, 10, 12, 10);
                }
                else if (n.Contains("report") || n.Contains("revenue") || n.Contains("sales"))
                {
                    g.DrawLine(p, 4, 17, 4, 11); g.DrawLine(p, 10, 17, 10, 3); g.DrawLine(p, 16, 17, 16, 8);
                }
                else if (n.Contains("categor"))
                {
                    g.DrawPolygon(p, new[] { new Point(3, 3), new Point(10, 3), new Point(18, 11), new Point(11, 18), new Point(3, 10) });
                    g.DrawEllipse(p, 6, 6, 2, 2);
                }
                else if (n.Contains("low") || n.Contains("expir"))
                {
                    g.DrawPolygon(p, new[] { new Point(10, 2), new Point(19, 17), new Point(1, 17) });
                    g.DrawLine(p, 10, 8, 10, 11); g.DrawLine(p, 10, 14, 10, 14.3f);
                }
                else if (n.Contains("approve"))
                {
                    g.DrawEllipse(p, 2, 2, 16, 16);
                    g.DrawLines(p, new[] { new Point(6, 10), new Point(9, 13), new Point(14, 7) });
                }
                else
                {
                    g.DrawLines(p, new[] { new Point(2, 3), new Point(5, 3), new Point(8, 13), new Point(16, 13), new Point(18, 6), new Point(6, 6) });
                    g.DrawEllipse(p, 7, 16, 2, 2); g.DrawEllipse(p, 14, 16, 2, 2);
                }
            }
            g.Restore(state);
        }
    }
}
