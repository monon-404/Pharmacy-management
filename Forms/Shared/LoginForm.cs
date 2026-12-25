using PharmacyManagement.Classes;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using PharmacyManagement.Forms.Admin;
using PharmacyManagement.Forms.Pharmacist;
using PharmacyManagement.Forms.Customer;
using PharmacyManagement.Forms.Cashier;

namespace PharmacyManagement.Forms.Shared
{
    public partial class LoginForm : Form
    {
        public LoginForm()
        {
            InitializeComponent();
            Classes.Theme.Apply(this);
        }
        private void chkShow_CheckedChanged(object sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar = !chkShow.Checked;
        }

        private void btnLogin_Click(object sender, EventArgs e)
        {
            string user = txtUsername.Text.Trim();
            string pass = txtPassword.Text;

            if (user == "" || pass == "")
            {
                MessageBox.Show("Enter your username and password.");
                return;
            }

            try
            {
                using (SqlConnection con = DB.Connect())
                {
                    con.Open();

                    string sql = @"SELECT UserID, Role FROM Users WHERE Username = @u AND PasswordHash = @p AND IsActive = 1";
                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.Parameters.AddWithValue("@u", user);
                        cmd.Parameters.AddWithValue("@p", Security.Hash(pass));

                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (!rd.Read())
                            {
                                MessageBox.Show("Invalid username or password.");
                                txtPassword.Clear();
                                txtPassword.Focus();
                                return;
                            }
                            Session.UserID = Convert.ToInt32(rd["UserID"]);
                            Session.Role = rd["Role"].ToString();
                            Session.UserName = user;
                        }
                    }

                    using (SqlCommand c1 = new SqlCommand("SELECT StaffID FROM Staff WHERE UserID = @id", con))
                    {
                        c1.Parameters.AddWithValue("@id", Session.UserID);
                        object s = c1.ExecuteScalar();
                        Session.StaffID = s == null ? 0 : Convert.ToInt32(s);
                    }
                    using (SqlCommand c2 = new SqlCommand("SELECT CustomerID FROM Customers WHERE UserID = @id", con))
                    {
                        c2.Parameters.AddWithValue("@id", Session.UserID);
                        object c = c2.ExecuteScalar();
                        Session.CustomerID = c == null ? 0 : Convert.ToInt32(c);
                    }
                }

                OpenDashboard();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Login failed.\n\n" + ex.Message);
            }
        }

        private void OpenDashboard()
        {
            Form next = null;

            switch (Session.Role)
            {
                case "Admin":
                    next = new AdminDashboard();
                    break;
                case "Pharmacist":
                    next = new PharmacistDashboard();
                    break;
                case "Cashier":
                    next = new CashierDashboard();
                    break;
                default:
                    next = new CustomerDashboard();
                    break;
            }
                
            this.Hide();
            next.FormClosed += (s, a) =>
            {
                Session.Clear();
                txtPassword.Clear();
                this.Show();
            };
            next.Show();
        }

        private void LinkRegister_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            new RegisterForm().ShowDialog();
        }

        private void linkForgot_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            new ForgotForm().ShowDialog();
        }
    }
}
