using System;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using MySql.Data.MySqlClient; 
using QRCoder;                

namespace ABARRO_IT201NS_LABACT2_FINAL
{
    public partial class Form1 : Form
    {
        private readonly string connectionString = "Server=localhost;Database=lost_and_found_db;Uid=root;Pwd=1234;";

        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.Items.Clear();
            cmbStatus.Items.AddRange(new object[] { "Lost", "Found", "Claimed" });
            cmbStatus.SelectedIndex = 1; 
            txtItemCode.ReadOnly = true;
            picQR.SizeMode = PictureBoxSizeMode.Zoom;
            RefreshSystemState();
            ClearInputs();
        }

        private void GeneratePlaceholderCode()
        {
            string uniqueId = Guid.NewGuid().ToString().Substring(0, 5).ToUpper();
            txtItemCode.Text = $"ITEM-2026-{uniqueId}";
        }

        private void LoadData(string searchQuery = "")
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    string query = "SELECT * FROM LostItems";
                    if (!string.IsNullOrEmpty(searchQuery))
                    {
                        query += " WHERE ItemName LIKE @search OR ItemCode LIKE @search OR LocationFound LIKE @search";
                    }

                    using (MySqlCommand cmd = new MySqlCommand(query, conn))
                    {
                        if (!string.IsNullOrEmpty(searchQuery))
                        {
                            cmd.Parameters.AddWithValue("@search", $"%{searchQuery}%");
                        }

                        using (MySqlDataAdapter adapter = new MySqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);
                            dgvItems.DataSource = dt;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error fetching data rows: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtItemName.Text))
            {
                MessageBox.Show("Item Name is a required field.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    string sql = @"INSERT INTO LostItems (ItemCode, ItemName, Description, LocationFound, DateReported, Status, QRCodeData) 
                                   VALUES (@code, @name, @desc, @loc, @date, @status, @qr);";

                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        string qrPayload = $"Code: {txtItemCode.Text} | Name: {txtItemName.Text} | Status: {cmbStatus.Text}";

                        cmd.Parameters.AddWithValue("@code", txtItemCode.Text);
                        cmd.Parameters.AddWithValue("@name", txtItemName.Text);
                        cmd.Parameters.AddWithValue("@desc", txtDescription.Text);
                        cmd.Parameters.AddWithValue("@loc", txtLocationFound.Text);
                        cmd.Parameters.AddWithValue("@date", dtpDateReported.Value.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@status", cmbStatus.Text);
                        cmd.Parameters.AddWithValue("@qr", qrPayload);

                        conn.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Item successfully registered!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshSystemState();
                ClearInputs();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Save Operation Interrupted: {ex.Message}", "Execution Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    string sql = @"UPDATE LostItems SET ItemName = @name, Description = @desc, 
                                   LocationFound = @loc, DateReported = @date, Status = @status 
                                   WHERE ItemCode = @code";

                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@name", txtItemName.Text);
                        cmd.Parameters.AddWithValue("@desc", txtDescription.Text);
                        cmd.Parameters.AddWithValue("@loc", txtLocationFound.Text);
                        cmd.Parameters.AddWithValue("@date", dtpDateReported.Value.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@status", cmbStatus.Text);
                        cmd.Parameters.AddWithValue("@code", txtItemCode.Text);

                        conn.Open();
                        int rowsAffected = cmd.ExecuteNonQuery();

                        if (rowsAffected > 0)
                        {
                            MessageBox.Show("Record updated successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else
                        {
                            MessageBox.Show("No matching Item Code found to update.", "System Notification", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
                RefreshSystemState();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Update Execution Interrupted: {ex.Message}", "Execution Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtItemCode.Text)) return;

            if (MessageBox.Show($"Are you sure you want to delete record {txtItemCode.Text} permanently?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (MySqlConnection conn = new MySqlConnection(connectionString))
                {
                    string sql = "DELETE FROM LostItems WHERE ItemCode = @code";
                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@code", txtItemCode.Text);
                        conn.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Record dropped successfully.", "Dropped Record", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshSystemState();
                ClearInputs();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Deletion Action Failed: {ex.Message}", "Execution Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnGenerateQR_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtItemCode.Text))
            {
                MessageBox.Show("No tracking item code sequence detected.", "Alert", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
            {
                string payload = $"Code: {txtItemCode.Text}\nName: {txtItemName.Text}\nStatus: {cmbStatus.Text}\nLoc: {txtLocationFound.Text}";
                using (QRCodeData qrCodeData = qrGenerator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q))
                {
                    using (PngByteQRCode qrCode = new PngByteQRCode(qrCodeData))
                    {
                        byte[] qrCodeBytes = qrCode.GetGraphic(20);
                        using (MemoryStream ms = new MemoryStream(qrCodeBytes))
                        {
                            picQR.Image = Image.FromStream(ms);
                        }
                    }
                }
            }
        }

        private void btnSaveQR_Click(object sender, EventArgs e)
        {
            if (picQR.Image == null)
            {
                MessageBox.Show("Generate a QR code tracking matrix map image sequence first.", "System Info", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "PNG Image Layout|*.png|JPEG Image Layout|*.jpg";
                sfd.FileName = $"{txtItemCode.Text}_QR_Matrix";
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    ImageFormat format = sfd.FileName.EndsWith(".jpg") ? ImageFormat.Jpeg : ImageFormat.Png;
                    picQR.Image.Save(sfd.FileName, format);
                    MessageBox.Show("QR Code image successfully exported to file path context.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadData(txtSearch.Text);
        }

        private void btnLoad_Click(object sender, EventArgs e)
        {
            RefreshSystemState();
            MessageBox.Show("Data logs synchronized and updated successfully.", "Synchronized", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void dgvItems_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                DataGridViewRow row = dgvItems.Rows[e.RowIndex];

                txtItemCode.Text = row.Cells["ItemCode"].Value?.ToString() ?? "";
                txtItemName.Text = row.Cells["ItemName"].Value?.ToString() ?? "";
                txtDescription.Text = row.Cells["Description"].Value?.ToString() ?? "";
                txtLocationFound.Text = row.Cells["LocationFound"].Value?.ToString() ?? "";

                if (row.Cells["DateReported"].Value != DBNull.Value && row.Cells["DateReported"].Value != null)
                {
                    dtpDateReported.Value = Convert.ToDateTime(row.Cells["DateReported"].Value);
                }

                cmbStatus.Text = row.Cells["Status"].Value?.ToString() ?? "Found";
                btnGenerateQR_Click(this, null);
            }
        }

        private void UpdateDashboard()
        {
            int lostCount = 0;
            int foundCount = 0;
            int claimedCount = 0;

            foreach (DataGridViewRow row in dgvItems.Rows)
            {
                if (row.Cells["Status"].Value == null) continue;

                string statusValue = row.Cells["Status"].Value.ToString();
                if (statusValue == "Lost") lostCount++;
                else if (statusValue == "Found") foundCount++;
                else if (statusValue == "Claimed") claimedCount++;
            }
            lblLostCount.Text = lostCount.ToString();
            lblFoundCount.Text = foundCount.ToString();
            lblClaimedCount.Text = claimedCount.ToString();
        }

        private void RefreshSystemState()
        {
            LoadData();
            UpdateDashboard();
        }

        private void ClearInputs()
        {
            GeneratePlaceholderCode();
            txtItemName.Clear();
            txtDescription.Clear();
            txtLocationFound.Clear();
            dtpDateReported.Value = DateTime.Now;
            if (cmbStatus.Items.Count > 0) cmbStatus.SelectedIndex = 1;
            picQR.Image = null;
        }
    }
}