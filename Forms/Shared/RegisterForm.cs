using PharmacyManagement.Classes;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PharmacyManagement.Forms.Shared
{
    public partial class RegisterForm : Form
    {
        public RegisterForm()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }
        private void RegisterForm_Load(object sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar = true;
            txtConfirm.UseSystemPasswordChar = true;
            this.AcceptButton = Register;
            this.CancelButton = btnBack;
        }

        private void Register_Click(object sender, EventArgs e)
        {
            string name = txtFullName.Text.Trim();
            string phone = txtPhone.Text.Trim();
            string email = txtEmail.Text.Trim();
            string address = txtAddress.Text.Trim();
            string user = txtUsername.Text.Trim();
            string pass = txtPassword.Text;
            string confirm = txtConfirm.Text;

            if (name == "" || phone == "" || user == "" || pass == "")
            {
                MessageBox.Show("Full name, phone, username and password are required.");
                return;
            }
            if (!Regex.IsMatch(phone, @"^\d{7,15}$"))
            {
                MessageBox.Show("Phone must contain digits only (7 to 15 digits).");
                return;
            }
            if (email != "" && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                MessageBox.Show("Enter a valid e-mail address.");
                return;
            }
            if (user.Length < 4)
            {
                MessageBox.Show("Username must be at least 4 characters.");
                return;
            }
            if (pass.Length < 6)
            {
                MessageBox.Show("Password must be at least 6 characters.");
                return;
            }
            if (pass != confirm)
            {
                MessageBox.Show("Passwords do not match.");
                txtConfirm.Clear();
                txtConfirm.Focus();
                return;
            }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();
                    using (SqlCommand chk = new SqlCommand("SELECT COUNT(*) FROM Users WHERE Username = @u", con))
                    {
                        chk.Parameters.AddWithValue("@u", user);
                        if ((int)chk.ExecuteScalar() > 0)
                        {
                            MessageBox.Show("That username is already taken.");
                            txtUsername.Focus();
                            return;
                        }
                    }

                    using (SqlTransaction tx = con.BeginTransaction())
                    {
                        try
                        {
                            SqlCommand cmdUser = new SqlCommand(
                                @"INSERT INTO Users (Username, PasswordHash, Role) OUTPUT INSERTED.UserID VALUES (@u, @p, 'Customer')", con, tx);
                            cmdUser.Parameters.AddWithValue("@u", user);
                            cmdUser.Parameters.AddWithValue("@p", Security.Hash(pass));
                            int userId = (int)cmdUser.ExecuteScalar();

                            SqlCommand cmdCust = new SqlCommand(
                                @"INSERT INTO Customers (UserID, FullName, Phone, Email, Address) VALUES (@id, @n, @ph, @em, @ad)", con, tx);
                            cmdCust.Parameters.AddWithValue("@id", userId);
                            cmdCust.Parameters.AddWithValue("@n", name);
                            cmdCust.Parameters.AddWithValue("@ph", phone);
                            cmdCust.Parameters.AddWithValue("@em", email == "" ? (object)DBNull.Value : email);
                            cmdCust.Parameters.AddWithValue("@ad", address == "" ? (object)DBNull.Value : address);
                            cmdCust.ExecuteNonQuery();

                            tx.Commit();
                        }
                        catch
                        {
                            tx.Rollback();
                            throw;
                        }
                    }
                }

                MessageBox.Show("Account created. You can now log in.", "Success",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                this.Close();
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                MessageBox.Show("That username is already taken.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Registration failed.\n\n" + ex.Message);
            }
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
