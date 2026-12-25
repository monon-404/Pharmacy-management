using PharmacyManagement.Classes;
using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Customer
{
    public partial class UploadPrescription : Form
    {
        private const int MaxFileMB = 5;
        private const int MaxPending = 5;
        private const int RxValidDays = 30;

        private string chosenFile = "";

        public UploadPrescription()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }

        private void UploadPrescription_Load(object sender, EventArgs e)
        {

            if (Session.CustomerID == 0)
            {
                MessageBox.Show("Your account has no customer profile, so you cannot upload prescriptions.");
                this.Close();
                return;
            }

            txtDoctor.MaxLength = 100;
            txtNotes.MaxLength = 280;
            picPreview.SizeMode = PictureBoxSizeMode.Zoom;
            lblFile.Text = "No file chosen";

            dtpIssue.Format = DateTimePickerFormat.Short;
            dtpIssue.MinDate = DateTime.Today.AddYears(-1);
            dtpIssue.MaxDate = DateTime.Today;
            dtpIssue.Value = DateTime.Today;

            dgvMine.ReadOnly = true;
            dgvMine.AllowUserToAddRows = false;
            dgvMine.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvMine.MultiSelect = false;
            dgvMine.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            this.FormClosed += (s, a) =>
            {
                if (picPreview.Image != null) picPreview.Image.Dispose();
            };

            LoadMine();
        }

        private void btnBrowse_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Choose your prescription image";
                ofd.Filter = "Images (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png";
                if (ofd.ShowDialog() != DialogResult.OK) return;

                FileInfo fi = new FileInfo(ofd.FileName);
                if (fi.Length > MaxFileMB * 1024 * 1024)
                {
                    MessageBox.Show("The image is larger than " + MaxFileMB + " MB. Please choose a smaller one.");
                    return;
                }

                Bitmap bmp;
                try
                {
                    using (FileStream fs = new FileStream(ofd.FileName, FileMode.Open, FileAccess.Read))
                    using (Image img = Image.FromStream(fs))
                    {
                        bmp = new Bitmap(img);
                    }
                }
                catch
                {
                    MessageBox.Show("That file is not a valid image.");
                    return;
                }

                if (picPreview.Image != null) picPreview.Image.Dispose();
                picPreview.Image = bmp;
                chosenFile = ofd.FileName;
                lblFile.Text = Path.GetFileName(ofd.FileName);
            }
        }

        private void btnSubmit_Click(object sender, EventArgs e)
        {
            string doctor = txtDoctor.Text.Trim();
            string notes = txtNotes.Text.Trim();

            if (doctor == "")
            { MessageBox.Show("Enter the doctor's name."); txtDoctor.Focus(); return; }
            if (chosenFile == "" || !File.Exists(chosenFile))
            { MessageBox.Show("Choose an image of your prescription first."); return; }
            if (dtpIssue.Value.Date > DateTime.Today)
            { MessageBox.Show("The issue date cannot be in the future."); return; }

            if (dtpIssue.Value.Date < DateTime.Today.AddDays(-RxValidDays) &&
                MessageBox.Show("This prescription is more than " + RxValidDays + " days old.\n" +
                                "The pharmacy may not accept it at the counter. Submit anyway?",
                                "Old prescription", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    using (SqlCommand chk = new SqlCommand(
                        "SELECT COUNT(*) FROM Prescriptions WHERE CustomerID = @c AND Status = 'Pending'", con))
                    {
                        chk.Parameters.AddWithValue("@c", Session.CustomerID);
                        if ((int)chk.ExecuteScalar() >= MaxPending)
                        {
                            MessageBox.Show("You already have " + MaxPending + " prescriptions waiting for verification.\n" +
                                            "Please wait for the pharmacist to review them.");
                            return;
                        }
                    }

                    string folder = Path.Combine(Application.StartupPath, "Prescriptions");
                    Directory.CreateDirectory(folder);
                    string fileName = "rx_" + Session.CustomerID + "_" + DateTime.Now.ToString("yyyyMMddHHmmss") + "_" +
                                      Guid.NewGuid().ToString("N").Substring(0, 6) +
                                      Path.GetExtension(chosenFile).ToLowerInvariant();
                    string dest = Path.Combine(folder, fileName);
                    File.Copy(chosenFile, dest);

                    try
                    {
                        using (SqlCommand cmd = new SqlCommand(
                            @"INSERT INTO Prescriptions (CustomerID, DoctorName, IssueDate, ImagePath, Notes)
                              VALUES (@c, @d, @i, @p, @n)", con))
                        {
                            cmd.Parameters.AddWithValue("@c", Session.CustomerID);
                            cmd.Parameters.AddWithValue("@d", doctor);
                            cmd.Parameters.AddWithValue("@i", dtpIssue.Value.Date);
                            cmd.Parameters.AddWithValue("@p", Path.Combine("Prescriptions", fileName));
                            cmd.Parameters.AddWithValue("@n", notes == "" ? (object)DBNull.Value : notes);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    catch
                    {
                        try { File.Delete(dest); } catch { }
                        throw;
                    }
                }

                MessageBox.Show("Your prescription was submitted.\nA pharmacist will review it, and you can follow the result below.");
                ClearForm();
                LoadMine();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not submit the prescription.\n\n" + ex.Message);
            }
        }

        private void ClearForm()
        {
            txtDoctor.Clear();
            txtNotes.Clear();
            dtpIssue.Value = DateTime.Today;
            chosenFile = "";
            lblFile.Text = "No file chosen";
            if (picPreview.Image != null)
            {
                picPreview.Image.Dispose();
                picPreview.Image = null;
            }
        }

        private void LoadMine()
        {
            try
            {
                using (SqlConnection con = DB.Connect())
                {

                    string sql = @"SELECT p.PrescriptionID AS [Rx #], p.IssueDate AS [Issued], p.DoctorName AS Doctor,
                                          p.Status, p.VerifiedDate AS [Decided on],
                                          CASE WHEN p.Notes LIKE 'Pharmacist: %' THEN SUBSTRING(p.Notes, 13, 300)
                                               ELSE '' END AS [Pharmacist note],
                                          p.ImagePath
                                   FROM Prescriptions p
                                   WHERE p.CustomerID = @c
                                   ORDER BY p.PrescriptionID DESC";
                    SqlDataAdapter da = new SqlDataAdapter(sql, con);
                    da.SelectCommand.Parameters.AddWithValue("@c", Session.CustomerID);
                    DataTable dt = new DataTable();
                    da.Fill(dt);
                    dgvMine.DataSource = dt;

                    dgvMine.Columns["ImagePath"].Visible = false;
                    dgvMine.Columns["Issued"].DefaultCellStyle.Format = "yyyy-MM-dd";
                    dgvMine.Columns["Decided on"].DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";

                    foreach (DataGridViewRow row in dgvMine.Rows)
                    {
                        switch (Convert.ToString(row.Cells["Status"].Value))
                        {
                            case "Pending": row.DefaultCellStyle.BackColor = Color.FromArgb(253, 230, 138); break;
                            case "Verified": row.DefaultCellStyle.BackColor = Color.FromArgb(187, 247, 208); break;
                            case "Rejected": row.DefaultCellStyle.BackColor = Color.FromArgb(254, 202, 202); break;
                        }
                    }
                    dgvMine.ClearSelection();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load your prescriptions.\n\n" + ex.Message +
                                "\n\nHave you run the revision 2 SQL migration?");
            }
        }

        private void dgvMine_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            string path = Convert.ToString(dgvMine.Rows[e.RowIndex].Cells["ImagePath"].Value);
            if (string.IsNullOrWhiteSpace(path)) return;

            string full = Path.IsPathRooted(path) ? path : Path.Combine(Application.StartupPath, path);
            if (!File.Exists(full)) { MessageBox.Show("The image file was not found."); return; }

            try
            {
                using (FileStream fs = new FileStream(full, FileMode.Open, FileAccess.Read))
                using (Image img = Image.FromStream(fs))
                using (Form f = new Form())
                {
                    f.Text = "Prescription image";
                    f.StartPosition = FormStartPosition.CenterParent;
                    f.Size = new Size(850, 680);
                    PictureBox pb = new PictureBox();
                    pb.Dock = DockStyle.Fill;
                    pb.SizeMode = PictureBoxSizeMode.Zoom;
                    pb.Image = new Bitmap(img);
                    f.Controls.Add(pb);
                    f.ShowDialog(this);
                    pb.Image.Dispose();
                }
            }
            catch
            {
                MessageBox.Show("The image could not be opened.");
            }
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}