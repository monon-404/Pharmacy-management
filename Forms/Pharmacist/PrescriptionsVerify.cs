using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Pharmacist
{
    public partial class PrescriptionsVerify : Form
    {
        private int selectedId = 0;
        private string selectedStatus = "";
        private bool loading = true;

        public PrescriptionsVerify()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void PrescriptionsVerify_Load(object sender, EventArgs e)
        {
            dgvRx.ReadOnly = true;
            dgvRx.AllowUserToAddRows = false;
            dgvRx.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvRx.MultiSelect = false;
            dgvRx.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            picPrescription.SizeMode = PictureBoxSizeMode.Zoom;
            txtNote.MaxLength = 280;

            cmbShow.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbShow.Items.AddRange(new object[] { "Pending", "Verified", "Rejected", "All" });
            cmbShow.SelectedIndex = 0;

            this.FormClosed += (s, a) =>
            {
                if (picPrescription.Image != null) picPrescription.Image.Dispose();
            };

            loading = false;
            LoadList();
        }

        private void cmbShow_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!loading) LoadList();
        }

        private void LoadList()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    string sql = @"SELECT p.PrescriptionID AS [Rx #], c.FullName AS Customer,
                                          p.DoctorName AS Doctor, p.IssueDate AS Issued, p.Status,
                                          ISNULL(st.FullName, '') AS [Decided by],
                                          p.VerifiedDate AS [Decided on],
                                          p.ImagePath, p.Notes
                                   FROM Prescriptions p
                                   JOIN Customers c ON c.CustomerID = p.CustomerID
                                   LEFT JOIN Staff st ON st.StaffID = p.VerifiedBy
                                   WHERE @f = 'All' OR p.Status = @f
                                   ORDER BY CASE WHEN p.Status = 'Pending' THEN 0 ELSE 1 END,
                                            CASE WHEN p.Status = 'Pending' THEN p.PrescriptionID END ASC,
                                            p.PrescriptionID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@f", cmbShow.Text == "" ? "Pending" : cmbShow.Text);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvRx.DataSource = dt;

                    dgvRx.Columns["ImagePath"].Visible = false;
                    dgvRx.Columns["Notes"].Visible = false;
                    dgvRx.Columns["Issued"].DefaultCellStyle.Format = "yyyy-MM-dd";
                    dgvRx.Columns["Decided on"].DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";

                    foreach (DataGridViewRow row in dgvRx.Rows)
                    {
                        switch (Convert.ToString(row.Cells["Status"].Value))
                        {
                            case "Pending": row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138); break;
                            case "Verified": row.DefaultCellStyle.BackColor = Color.FromArgb(187, 247, 208); break;
                            case "Rejected": row.DefaultCellStyle.BackColor = Color.FromArgb(254, 202, 202); break;
                        }
                    }
                    lblCount.Text = dt.Rows.Count + " prescription(s)";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load prescriptions.\n\n" + ex.Message +
                                "\n\nHave you run the revision 2 SQL migration (VerifiedDate column)?");
            }
            ClearDetails();
        }

        private void dgvRx_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            DataGridViewRow r = dgvRx.Rows[e.RowIndex];

            selectedId = Convert.ToInt32(r.Cells["Rx #"].Value);
            selectedStatus = Convert.ToString(r.Cells["Status"].Value);
            string notes = Convert.ToString(r.Cells["Notes"].Value);

            lblCustomer.Text = "Customer: " + Convert.ToString(r.Cells["Customer"].Value);
            lblDoctor.Text = "Doctor: " + Convert.ToString(r.Cells["Doctor"].Value);
            lblIssued.Text = "Issued: " + Convert.ToDateTime(r.Cells["Issued"].Value).ToString("yyyy-MM-dd");
            lblStatus.Text = "Status: " + selectedStatus;

            bool pending = selectedStatus == "Pending";
            if (pending)
            {
                lblCustNote.Text = "Customer note: " + (notes == "" ? "(none)" : notes);
                txtNote.Clear();
            }
            else
            {
                lblCustNote.Text = "";
                txtNote.Text = notes;
            }
            txtNote.ReadOnly = !pending;
            btnVerify.Enabled = pending;
            btnReject.Enabled = pending;

            ShowImage(Convert.ToString(r.Cells["ImagePath"].Value));
        }

        private void ClearDetails()
        {
            selectedId = 0;
            selectedStatus = "";
            lblCustomer.Text = "Customer:";
            lblDoctor.Text = "Doctor:";
            lblIssued.Text = "Issued:";
            lblStatus.Text = "Status:";
            lblCustNote.Text = "";
            txtNote.Clear();
            txtNote.ReadOnly = true;
            btnVerify.Enabled = false;
            btnReject.Enabled = false;
            ShowImage("");
            dgvRx.ClearSelection();
        }

        private void ShowImage(string path)
        {
            if (picPrescription.Image != null)
            {
                picPrescription.Image.Dispose();
                picPrescription.Image = null;
            }
            if (string.IsNullOrWhiteSpace(path)) return;

            string full = Path.IsPathRooted(path) ? path : Path.Combine(Application.StartupPath, path);
            if (!File.Exists(full)) return;

            try
            {

                using (FileStream fs = new FileStream(full, FileMode.Open, FileAccess.Read))
                using (Image img = Image.FromStream(fs))
                {
                    picPrescription.Image = new Bitmap(img);
                }
            }
            catch
            {
                picPrescription.Image = null;
            }
        }
        private void picPrescription_DoubleClick(object sender, EventArgs e)
        {
            if (picPrescription.Image == null) return;
            using (Form f = new Form())
            {
                f.Text = "Prescription image";
                f.StartPosition = FormStartPosition.CenterParent;
                f.Size = new Size(850, 680);
                PictureBox pb = new PictureBox();
                pb.Dock = DockStyle.Fill;
                pb.SizeMode = PictureBoxSizeMode.Zoom;
                pb.Image = picPrescription.Image;
                f.Controls.Add(pb);
                f.ShowDialog(this);
                pb.Image = null;
            }
        }

        private void btnVerify_Click(object sender, EventArgs e)
        {
            Decide("Verified");
        }

        private void btnReject_Click(object sender, EventArgs e)
        {
            Decide("Rejected");
        }

        private void Decide(string newStatus)
        {
            if (Session.Role != "Pharmacist" || Session.StaffID == 0)
            { MessageBox.Show("Only a pharmacist can decide prescriptions."); return; }
            if (selectedId == 0 || selectedStatus != "Pending")
            { MessageBox.Show("Select a pending prescription first."); return; }

            string note = txtNote.Text.Trim();
            if (newStatus == "Rejected" && note == "")
            { MessageBox.Show("Write a short reason before rejecting."); txtNote.Focus(); return; }

            string word = newStatus == "Verified" ? "verify" : "reject";
            if (MessageBox.Show("Do you want to " + word + " prescription #" + selectedId + "?", "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            int changed;
            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        @"UPDATE Prescriptions
                          SET Status = @s, VerifiedBy = @v, VerifiedDate = GETDATE(),
                              Notes = CASE WHEN @n IS NULL THEN Notes ELSE @n END
                          WHERE PrescriptionID = @id AND Status = 'Pending'", con)) 
                    {
                        cmd.Parameters.AddWithValue("@s", newStatus);
                        cmd.Parameters.AddWithValue("@v", Session.StaffID);
                        cmd.Parameters.Add("@n", SqlDbType.NVarChar, 300).Value =
                            note == "" ? (object)DBNull.Value : "Pharmacist: " + note;
                        cmd.Parameters.AddWithValue("@id", selectedId);
                        changed = cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the decision.\n\n" + ex.Message);
                return;
            }

            if (changed == 0)
                MessageBox.Show("This prescription was already decided. The list will refresh.");
            else
                MessageBox.Show("Prescription " + (newStatus == "Verified" ? "verified." : "rejected."));

            LoadList();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}   