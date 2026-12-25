using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Cashier
{
    public partial class Invoice : Form
    {
        private const string ShopName = "9RT Pharmacy";
        private const string ShopAddress = "Kuratoli, In front of AIUB Campus";
        private const string ShopPhone = "Phone: 01676767671";

        private int saleId;
        private DataTable items = new DataTable();
        private string cashier = "", customer = "Walk-in", payMethod = "";
        private DateTime SalesDate;
        private decimal total = 0, paid = 0;
        private bool hasPayment = false;
        private PrintDocument doc = new PrintDocument();

        public Invoice() : this(0) { }

        public Invoice(int saleId)
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
            this.saleId = saleId;
        }

        private void Invoice_Load(object sender, EventArgs e)
        {
            this.StartPosition = FormStartPosition.CenterParent;

            if (!LoadData())
            {
                this.Close();
                return;
            }

            try
            {
                int height = 340 + 18 * items.Rows.Count;
                doc.DefaultPageSettings.PaperSize = new PaperSize("Receipt", 315, height);
                doc.DefaultPageSettings.Margins = new Margins(10, 10, 10, 10);
                doc.PrintPage += DrawReceipt;

                ppc.Document = doc;
                ppc.AutoZoom = true;
                ppc.UseAntiAlias = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("The receipt preview is unavailable (is a printer installed?).\n\n" + ex.Message);
                btnPrint.Enabled = false;
            }
        }

        private bool LoadData()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    using (SqlCommand cmd = new SqlCommand(
                        @"SELECT s.SalesDate, st.FullName, ISNULL(c.FullName, 'Walk-in')
                          FROM Sales s
                          JOIN Staff st ON st.StaffID = s.StaffID
                          LEFT JOIN Customers c ON c.CustomerID = s.CustomerID
                          WHERE s.SaleID = @id", con))
                    {
                        cmd.Parameters.AddWithValue("@id", saleId);
                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (!rd.Read())
                            {
                                MessageBox.Show("Sale #" + saleId + " was not found.");
                                return false;
                            }
                            SalesDate = rd.GetDateTime(0);
                            cashier = rd.GetString(1);
                            customer = rd.GetString(2);
                        }
                    }

                    SqlDataAdapter da = new SqlDataAdapter(
                        @"SELECT m.MedicineName AS Item, si.Quantity AS Qty, si.UnitPrice AS Price,
                                 si.Quantity * si.UnitPrice AS Total
                          FROM SalesItems si JOIN Medicines m ON m.MedicineID = si.MedicineID
                          WHERE si.SaleID = @id ORDER BY m.MedicineName", con);
                    da.SelectCommand.Parameters.AddWithValue("@id", saleId);
                    da.Fill(items);

                    object t = items.Compute("SUM(Total)", "");
                    total = (t == null || t == DBNull.Value) ? 0 : Convert.ToDecimal(t);

                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT TOP 1 Method, AmountPaid FROM Payments WHERE SaleID = @id ORDER BY PaymentID", con))
                    {
                        cmd.Parameters.AddWithValue("@id", saleId);
                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (rd.Read())
                            {
                                hasPayment = true;
                                payMethod = rd.GetString(0);
                                paid = rd.GetDecimal(1);
                            }
                        }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the invoice.\n\n" + ex.Message);
                return false;
            }
        }

        private void DrawReceipt(object sender, PrintPageEventArgs e)
        {
            Graphics g = e.Graphics;
            float x = e.MarginBounds.Left, w = e.MarginBounds.Width, y = e.MarginBounds.Top;

            using (Font fTitle = new Font("Segoe UI", 11, FontStyle.Bold))
            using (Font fBold = new Font("Segoe UI", 8, FontStyle.Bold))
            using (Font fBody = new Font("Segoe UI", 8))
            using (Font fSmall = new Font("Segoe UI", 7))
            using (StringFormat center = new StringFormat { Alignment = StringAlignment.Center })
            using (StringFormat right = new StringFormat { Alignment = StringAlignment.Far })
            using (StringFormat left = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                float lh = fBody.GetHeight(g) + 2;
                g.DrawString(ShopName, fTitle, Brushes.Black, new RectangleF(x, y, w, fTitle.GetHeight(g)), center);
                y += fTitle.GetHeight(g) + 2;
                g.DrawString(ShopAddress, fSmall, Brushes.Gray, new RectangleF(x, y, w, lh), center);
                y += lh - 2;
                g.DrawString(ShopPhone, fSmall, Brushes.Gray, new RectangleF(x, y, w, lh), center);
                y += lh + 2;
                g.DrawLine(Pens.Black, x, y, x + w, y);
                y += 6;

                g.DrawString("Invoice #" + saleId, fBold, Brushes.Black, x, y);
                g.DrawString(SalesDate.ToString("yyyy-MM-dd HH:mm"), fBody, Brushes.Black, new RectangleF(x, y, w, lh), right);
                y += lh;
                g.DrawString("Cashier: " + cashier, fBody, Brushes.Black, new RectangleF(x, y, w, lh), left);
                y += lh;
                g.DrawString("Customer: " + customer, fBody, Brushes.Black, new RectangleF(x, y, w, lh), left);
                y += lh + 2;
                g.DrawLine(Pens.Black, x, y, x + w, y);
                y += 4;

                float nameW = w - 140, qtyX = x + nameW, priceX = qtyX + 30, totalX = priceX + 50;
                g.DrawString("Item", fBold, Brushes.Black, new RectangleF(x, y, nameW, lh), left);
                g.DrawString("Qty", fBold, Brushes.Black, new RectangleF(qtyX, y, 30, lh), right);
                g.DrawString("Price", fBold, Brushes.Black, new RectangleF(priceX, y, 50, lh), right);
                g.DrawString("Total", fBold, Brushes.Black, new RectangleF(totalX, y, 60, lh), right);
                y += lh;
                g.DrawLine(Pens.Gray, x, y, x + w, y);
                y += 3;

                foreach (DataRow r in items.Rows)
                {
                    g.DrawString(Convert.ToString(r["Item"]), fBody, Brushes.Black, new RectangleF(x, y, nameW - 4, lh), left);
                    g.DrawString(Convert.ToString(r["Qty"]), fBody, Brushes.Black, new RectangleF(qtyX, y, 30, lh), right);
                    g.DrawString(Convert.ToDecimal(r["Price"]).ToString("N2"), fBody, Brushes.Black, new RectangleF(priceX, y, 50, lh), right);
                    g.DrawString(Convert.ToDecimal(r["Total"]).ToString("N2"), fBody, Brushes.Black, new RectangleF(totalX, y, 60, lh), right);
                    y += lh;
                }
                y += 2;
                g.DrawLine(Pens.Black, x, y, x + w, y);
                y += 4;

                g.DrawString("TOTAL", fBold, Brushes.Black, x, y);
                g.DrawString(total.ToString("N2"), fBold, Brushes.Black, new RectangleF(x, y, w, lh), right);
                y += lh + 2;

                if (hasPayment)
                {
                    g.DrawString("Paid (" + payMethod + ")", fBody, Brushes.Black, x, y);
                    g.DrawString(paid.ToString("N2"), fBody, Brushes.Black, new RectangleF(x, y, w, lh), right);
                    y += lh;
                    if (paid > total)
                    {
                        g.DrawString("Change", fBody, Brushes.Black, x, y);
                        g.DrawString((paid - total).ToString("N2"), fBody, Brushes.Black, new RectangleF(x, y, w, lh), right);
                        y += lh;
                    }
                }
                else
                {
                    g.DrawString("PAYMENT NOT RECEIVED", fBold, Brushes.Black, new RectangleF(x, y, w, lh), center);
                    y += lh;
                }

                y += 4;
                g.DrawLine(Pens.Black, x, y, x + w, y);
                y += 6;
                g.DrawString("Thank you. Get well soon!", fSmall, Brushes.Gray, new RectangleF(x, y, w, lh), center);
            }
            e.HasMorePages = false;
        }

        private void btnPrint_Click(object sender, EventArgs e)
        {
            try
            {
                using (PrintDialog dlg = new PrintDialog())
                {
                    dlg.Document = doc;
                    if (dlg.ShowDialog() == DialogResult.OK) doc.Print();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not print.\n\n" + ex.Message);
            }
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}