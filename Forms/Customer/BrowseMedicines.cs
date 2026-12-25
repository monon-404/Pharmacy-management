using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Customer
{
    public partial class BrowseMedicines : Form
    {
        private bool loading = true;

        public BrowseMedicines()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void BrowseMedicines_Load(object sender, EventArgs e)
        {
            dgvMedicines.ReadOnly = true;
            dgvMedicines.AllowUserToAddRows = false;
            dgvMedicines.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvMedicines.MultiSelect = false;
            dgvMedicines.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            cmbCategory.DropDownStyle = ComboBoxStyle.DropDownList;
            LoadCategories();

            loading = false;
            LoadMedicines();
        }

        private void LoadCategories()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    DataTable dt = new DataTable();
                    new SqlDataAdapter(
                        @"SELECT 0 AS CategoryID, 'All categories' AS CategoryName, 0 AS SortKey
                          UNION ALL
                          SELECT CategoryID, CategoryName, 1 FROM Categories
                          ORDER BY SortKey, CategoryName", con).Fill(dt);
                    cmbCategory.DataSource = dt;
                    cmbCategory.DisplayMember = "CategoryName";
                    cmbCategory.ValueMember = "CategoryID";
                    cmbCategory.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load categories.\n\n" + ex.Message);
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e) { if (!loading) LoadMedicines(); }
        private void cmbCategory_SelectedIndexChanged(object s, EventArgs e) { if (!loading) LoadMedicines(); }
        private void chkInStock_CheckedChanged(object sender, EventArgs e) { if (!loading) LoadMedicines(); }

        private void LoadMedicines()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT m.MedicineName AS Medicine, ISNULL(m.GenericName, '') AS Generic,
                                          c.CategoryName AS Category, m.Price,
                                          CASE WHEN h.OnHand <= 0 THEN 'Out of stock'
                                               WHEN m.RequiresPrescription = 1 THEN 'Prescription needed'
                                               WHEN h.OnHand <= m.ReorderLevel THEN 'Low stock'
                                               ELSE 'In stock' END AS Availability
                                   FROM Medicines m
                                   JOIN Categories c ON c.CategoryID = m.CategoryID
                                   CROSS APPLY (SELECT ISNULL(SUM(s.Quantity), 0) AS OnHand
                                                FROM Stock s
                                                WHERE s.MedicineID = m.MedicineID
                                                      AND s.ExpiryDate > CAST(GETDATE() AS DATE)) h
                                   WHERE m.IsActive = 1
                                         AND (m.MedicineName LIKE @s OR m.GenericName LIKE @s)
                                         AND (@cat = 0 OR m.CategoryID = @cat)
                                         AND (@instock = 0 OR h.OnHand > 0)
                                   ORDER BY m.MedicineName";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@s", "%" + txtSearch.Text.Trim() + "%");
                    da.SelectCommand.Parameters.AddWithValue("@cat", cmbCategory.SelectedValue is int ? (int)cmbCategory.SelectedValue : 0);
                    da.SelectCommand.Parameters.AddWithValue("@instock", chkInStock.Checked ? 1 : 0);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvMedicines.DataSource = dt;
                    dgvMedicines.Columns["Price"].DefaultCellStyle.Format = "N2";

                    foreach (DataGridViewRow row in dgvMedicines.Rows)
                    {
                        switch (Convert.ToString(row.Cells["Availability"].Value))
                        {
                            case "Out of stock":
                                row.DefaultCellStyle.ForeColor = Color.Gray;
                                break;
                            case "Prescription needed":
                                row.DefaultCellStyle.BackColor = Color.FromArgb(237, 233, 254);
                                break;
                            case "Low stock":
                                row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138);
                                break;
                        }
                    }
                    dgvMedicines.ClearSelection();
                    lblCount.Text = "Showing " + dt.Rows.Count + " medicine(s)";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load medicines.\n\n" + ex.Message);
            }
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}