using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Collections.Generic;

namespace PharmacyManagement.Forms.Admin
{
    public partial class Reports : Form
    {
        private bool loading = true;
        private int printRow = 0;

        public Reports()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void Reports_Load(object sender, EventArgs e)
        {
            cmbReport.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbReport.Items.AddRange(new object[]
            {
                "Daily sales",
                "Sales by cashier",
                "Top selling medicines",
                "Stock on hand",
                "Low stock",
                "Expiring and expired batches",
                "Purchases by supplier"
            });

            dgvReport.ReadOnly = true;
            dgvReport.AllowUserToAddRows = false;
            dgvReport.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvReport.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            DateTime today = DateTime.Today;
            dtpFrom.Value = new DateTime(today.Year, today.Month, 1);
            dtpTo.Value = today;

            cmbReport.SelectedIndex = 0;
            loading = false;
            GenerateReport();
        }

        private void cmbReport_SelectedIndexChanged(object sender, EventArgs e)
        {
            int i = cmbReport.SelectedIndex;
            bool usesDates = (i == 0 || i == 1 || i == 2 || i == 6);
            dtpFrom.Enabled = usesDates;
            dtpTo.Enabled = usesDates;
            if (!loading) GenerateReport();
        }

        private void btnGenerate_Click(object sender, EventArgs e)
        {
            GenerateReport();
        }

        private string GetSql(int index)
        {
            switch (index)
            {
                case 0:
                    return @"SELECT CAST(s.SalesDate AS DATE) AS [Day],
                                    COUNT(DISTINCT s.SaleID) AS Invoices,
                                    SUM(si.Quantity) AS [Items sold],
                                    SUM(si.Quantity * si.UnitPrice) AS Revenue
                             FROM Sales s JOIN SalesItems si ON si.SaleID = s.SaleID
                             WHERE s.SalesDate >= @from AND s.SalesDate < DATEADD(DAY, 1, @to)
                             GROUP BY CAST(s.SalesDate AS DATE)
                             ORDER BY CAST(s.SalesDate AS DATE) DESC";

                case 1: 
                    return @"SELECT st.FullName AS Cashier,
                                    COUNT(DISTINCT s.SaleID) AS Invoices,
                                    SUM(si.Quantity) AS [Items sold],
                                    SUM(si.Quantity * si.UnitPrice) AS Revenue
                             FROM Sales s
                             JOIN Staff st ON st.StaffID = s.StaffID
                             JOIN SalesItems si ON si.SaleID = s.SaleID
                             WHERE s.SalesDate >= @from AND s.SalesDate < DATEADD(DAY, 1, @to)
                             GROUP BY st.FullName
                             ORDER BY SUM(si.Quantity * si.UnitPrice) DESC";

                case 2: 
                    return @"SELECT m.MedicineName AS Medicine,
                                    SUM(si.Quantity) AS [Units sold],
                                    SUM(si.Quantity * si.UnitPrice) AS Revenue
                             FROM SalesItems si
                             JOIN Sales s ON s.SaleID = si.SaleID
                             JOIN Medicines m ON m.MedicineID = si.MedicineID
                             WHERE s.SalesDate >= @from AND s.SalesDate < DATEADD(DAY, 1, @to)
                             GROUP BY m.MedicineName
                             ORDER BY SUM(si.Quantity) DESC";

                case 3: 
                    return StockSql();

                case 4:
                    return "SELECT * FROM (" + StockSql() + ") x WHERE x.Sellable <= x.[Reorder level] ORDER BY x.Medicine";

                case 5:
                    return @"SELECT m.MedicineName AS Medicine, s.BatchNo AS Batch, s.Quantity,
                                    s.ExpiryDate AS [Expiry date],
                                    CASE WHEN s.ExpiryDate <= CAST(GETDATE() AS DATE) THEN 'Expired'
                                         ELSE 'Expires in ' + CAST(DATEDIFF(DAY, GETDATE(), s.ExpiryDate) AS VARCHAR(10)) + ' days'
                                    END AS Status
                             FROM Stock s JOIN Medicines m ON m.MedicineID = s.MedicineID
                             WHERE s.Quantity > 0
                                   AND s.ExpiryDate <= DATEADD(DAY, 30, CAST(GETDATE() AS DATE))
                             ORDER BY s.ExpiryDate";

                default:
                    return @"SELECT sp.SupplierName AS Supplier,
                                    COUNT(DISTINCT p.PurchaseID) AS Purchases,
                                    SUM(pi.Quantity) AS [Units bought],
                                    SUM(pi.Quantity * pi.UnitCost) AS [Total cost]
                             FROM Purchases p
                             JOIN Suppliers sp ON sp.SupplierID = p.SupplierID
                             JOIN PurchaseItems pi ON pi.PurchaseID = p.PurchaseID
                             WHERE p.PurchaseDate >= @from AND p.PurchaseDate <= @to
                             GROUP BY sp.SupplierName
                             ORDER BY SUM(pi.Quantity * pi.UnitCost) DESC";
            }
        }

        private string StockSql()
        {
            return @"SELECT m.MedicineName AS Medicine, c.CategoryName AS Category,
                            ISNULL(SUM(CASE WHEN s.ExpiryDate >  CAST(GETDATE() AS DATE) THEN s.Quantity ELSE 0 END), 0) AS Sellable,
                            ISNULL(SUM(CASE WHEN s.ExpiryDate <= CAST(GETDATE() AS DATE) THEN s.Quantity ELSE 0 END), 0) AS Expired,
                            m.ReorderLevel AS [Reorder level]
                     FROM Medicines m
                     JOIN Categories c ON c.CategoryID = m.CategoryID
                     LEFT JOIN Stock s ON s.MedicineID = m.MedicineID
                     WHERE m.IsActive = 1
                     GROUP BY m.MedicineID, m.MedicineName, c.CategoryName, m.ReorderLevel";
        }

        private void GenerateReport()
        {
            if (cmbReport.SelectedIndex < 0) return;

            if (dtpFrom.Enabled && dtpFrom.Value.Date > dtpTo.Value.Date)
            {
                MessageBox.Show("'From' date cannot be after 'To' date.");
                return;
            }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    SqlDataAdapter da = new SqlDataAdapter(GetSql(cmbReport.SelectedIndex), con);
                    da.SelectCommand.Parameters.AddWithValue("@from", dtpFrom.Value.Date);
                    da.SelectCommand.Parameters.AddWithValue("@to", dtpTo.Value.Date);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvReport.DataSource = dt;
                    FormatGrid();
                    LoadSummary(con);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not generate the report.\n\n" + ex.Message);
            }
        }

        private void LoadSummary(SqlConnection con)
        {
            string sql = @"SELECT ISNULL(SUM(si.Quantity * si.UnitPrice), 0),
                                  COUNT(DISTINCT s.SaleID),
                                  ISNULL(SUM(si.Quantity), 0)
                           FROM Sales s JOIN SalesItems si ON si.SaleID = s.SaleID
                           WHERE s.SalesDate >= @from AND s.SalesDate < DATEADD(DAY, 1, @to)";
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@from", dtpFrom.Value.Date);
                cmd.Parameters.AddWithValue("@to", dtpTo.Value.Date);
                if (con.State != ConnectionState.Open) con.Open();
                using (SqlDataReader rd = cmd.ExecuteReader())
                {
                    if (rd.Read())
                    {
                        lblRevenue.Text = Convert.ToDecimal(rd[0]).ToString("N2");
                        lblInvoices.Text = Convert.ToInt32(rd[1]).ToString();
                        lblItems.Text = Convert.ToInt32(rd[2]).ToString();
                    }
                }
            }
        }

        private void FormatGrid()
        {
            foreach (DataGridViewColumn col in dgvReport.Columns)
            {
                if (col.ValueType == typeof(decimal))
                {
                    col.DefaultCellStyle.Format = "N2";
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                else if (col.ValueType == typeof(DateTime))
                {
                    col.DefaultCellStyle.Format = "yyyy-MM-dd";
                }
            }

            bool hasStatus = dgvReport.Columns.Contains("Status");
            foreach (DataGridViewRow row in dgvReport.Rows)
            {
                if (hasStatus)
                {
                    string st = Convert.ToString(row.Cells["Status"].Value);
                    if (st == "Expired") row.DefaultCellStyle.BackColor = Color.FromArgb(254, 202, 202);
                    else if (st.StartsWith("Expires")) row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);
                }
                else if (cmbReport.SelectedIndex == 4)
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);
                }
            }
        }

        private void btnPrint_Click(object sender, EventArgs e)
        {
            if (dgvReport.Rows.Count == 0)
            {
                MessageBox.Show("Generate a report first.");
                return;
            }

            printRow = 0;
            PrintDocument pd = new PrintDocument();
            pd.PrintPage += PrintReportPage;

            using (PrintPreviewDialog preview = new PrintPreviewDialog())
            {
                preview.Document = pd;
                preview.Width = 900;
                preview.Height = 700;
                preview.ShowDialog();
            }
        }

        private void PrintReportPage(object sender, PrintPageEventArgs e)
        {
            Rectangle area = e.MarginBounds;
            int x = area.Left, y = area.Top;

            using (Font titleFont = new Font("Segoe UI", 14, FontStyle.Bold))
            using (Font subFont = new Font("Segoe UI", 9))
            using (Font headFont = new Font("Segoe UI", 9, FontStyle.Bold))
            using (Font bodyFont = new Font("Segoe UI", 9))
            using (StringFormat fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                e.Graphics.DrawString(cmbReport.Text, titleFont, Brushes.Black, x, y);
                y += 28;

                string sub = dtpFrom.Enabled
                    ? "Period: " + dtpFrom.Value.ToString("yyyy-MM-dd") + " to " + dtpTo.Value.ToString("yyyy-MM-dd")
                    : "As of " + DateTime.Today.ToString("yyyy-MM-dd");
                e.Graphics.DrawString(sub, subFont, Brushes.Gray, x, y);
                y += 26;

                List<DataGridViewColumn> cols = new List<DataGridViewColumn>();
                foreach (DataGridViewColumn c in dgvReport.Columns) if (c.Visible) cols.Add(c);
                float colW = (float)area.Width / cols.Count;
                int rowH = 22;

                for (int i = 0; i < cols.Count; i++)
                    e.Graphics.DrawString(cols[i].HeaderText, headFont, Brushes.Black,
                                          new RectangleF(x + i * colW, y, colW - 4, rowH), fmt);
                y += rowH;
                e.Graphics.DrawLine(Pens.Black, x, y, area.Right, y);
                y += 4;

                while (printRow < dgvReport.Rows.Count)
                {
                    if (y + rowH > area.Bottom)
                    {
                        e.HasMorePages = true;
                        return;
                    }
                    DataGridViewRow row = dgvReport.Rows[printRow];
                    for (int i = 0; i < cols.Count; i++)
                    {
                        string text = Convert.ToString(row.Cells[cols[i].Index].FormattedValue);
                        e.Graphics.DrawString(text, bodyFont, Brushes.Black,
                                              new RectangleF(x + i * colW, y, colW - 4, rowH), fmt);
                    }
                    y += rowH;
                    printRow++;
                }
                e.HasMorePages = false;
            }
        }
    }
}