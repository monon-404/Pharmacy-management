using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Cashier
{
    public partial class Payment : Form
    {
        private int saleId;
        private decimal totalDue = 0;

        public bool Paid { get; private set; }

        public Payment() : this(0) { }

        public Payment(int saleId)
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
            this.saleId = saleId;
        }

        private void Payment_Load(object sender, EventArgs e)
        {
            this.AcceptButton = btnConfirm;
            this.CancelButton = btnCancel;
            txtChange.ReadOnly = true;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"SELECT ISNULL(c.FullName, 'Walk-in') AS Customer,
                                 ISNULL(SUM(si.Quantity * si.UnitPrice), 0) AS Total,
                                 (SELECT COUNT(*) FROM Payments p WHERE p.SaleID = s.SaleID) AS PaidCount
                          FROM Sales s
                          LEFT JOIN Customers c ON c.CustomerID = s.CustomerID
                          LEFT JOIN SalesItems si ON si.SaleID = s.SaleID
                          WHERE s.SaleID = @id
                          GROUP BY s.SaleID, c.FullName", con))
                    {
                        cmd.Parameters.AddWithValue("@id", saleId);
                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (!rd.Read())
                            {
                                MessageBox.Show("Sale #" + saleId + " was not found.");
                                this.Close();
                                return;
                            }
                            lblCustomer.Text = "Customer: " + rd.GetString(0);
                            totalDue = rd.GetDecimal(1);
                            if (rd.GetInt32(2) > 0)
                            {
                                Paid = true;
                                MessageBox.Show("Sale #" + saleId + " has already been paid.");
                                this.Close();
                                return;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the sale.\n\n" + ex.Message);
                this.Close();
                return;
            }

            if (totalDue <= 0)
            {
                MessageBox.Show("This sale has no items, so there is nothing to pay.");
                this.Close();
                return;
            }

            lblSale.Text = "Sale #" + saleId;
            lblTotal.Text = "$" + totalDue.ToString("N2");

            cmbMethod.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbMethod.Items.AddRange(new object[] { "Cash", "Card", "Mobile" });
            cmbMethod.SelectedIndex = 0;
        }

        private void cmbMethod_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (totalDue <= 0) return;

            if (cmbMethod.Text == "Cash")
            {
                txtPaid.ReadOnly = false;
                txtPaid.Clear();
                txtPaid.Focus();
            }
            else
            {
                txtPaid.Text = totalDue.ToString("0.00");
                txtPaid.ReadOnly = true;
            }
        }

        private void txtPaid_TextChanged(object sender, EventArgs e)
        {
            decimal paid;
            txtChange.Text = decimal.TryParse(txtPaid.Text.Trim(), out paid) && paid >= totalDue
                             ? (paid - totalDue).ToString("0.00") : "";
        }

        private void btnConfirm_Click(object sender, EventArgs e)
        {
            decimal paid;
            if (!decimal.TryParse(txtPaid.Text.Trim(), out paid) || paid <= 0 || paid > 99999999)
            { MessageBox.Show("Enter the amount received."); txtPaid.Focus(); return; }

            if (cmbMethod.Text == "Cash" && paid < totalDue)
            { MessageBox.Show("The amount received is less than the total due."); txtPaid.Focus(); return; }
            if (cmbMethod.Text != "Cash" && paid != totalDue)
            { MessageBox.Show("Card and mobile payments must equal the total."); return; }

            int inserted;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"INSERT INTO Payments (SaleID, Method, AmountPaid)
                          SELECT @s, @m, @a
                          WHERE NOT EXISTS (SELECT 1 FROM Payments WHERE SaleID = @s)", con))
                    {
                        cmd.Parameters.AddWithValue("@s", saleId);
                        cmd.Parameters.AddWithValue("@m", cmbMethod.Text);
                        cmd.Parameters.AddWithValue("@a", paid);
                        inserted = cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the payment.\n\n" + ex.Message);
                return;
            }

            if (inserted == 0)
            {
                MessageBox.Show("This sale was already paid.");
                Paid = true;
                this.Close();
                return;
            }

            Paid = true;
            using (Invoice inv = new Invoice(saleId))
            {
                inv.ShowDialog(this);
            }
            this.DialogResult = DialogResult.OK;
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            Paid = false;
            this.Close();
        }

        private void lblCustomer_Click(object sender, EventArgs e)
        {

        }

        private void lblSale_Click(object sender, EventArgs e)
        {

        }
    }
}