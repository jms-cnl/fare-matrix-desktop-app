using GMap.NET;
using GMap.NET.MapProviders;
using GMap.NET.WindowsForms;
using MySql.Data.MySqlClient;
using Org.BouncyCastle.Crypto.Macs;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using GMap.NET.WindowsForms.Markers;

namespace CommuterFareTrackerSystem
{

    public partial class Form1 : Form
    {
        private MySqlConnection conn;
        private readonly string connStr = Environment.GetEnvironmentVariable("COMMUTER_FARE_DB_CONNECTION")
            ?? "server=127.0.0.1;user=root;database=fare;port=3306;";
        private List<PointLatLng> _points;
        private readonly Dictionary<string, PointLatLng> fallbackLocations = new Dictionary<string, PointLatLng>
        {
            { "Cavite State University - Silang Campus", new PointLatLng(14.2194, 120.9742) },
            { "Tagaytay Rotonda", new PointLatLng(14.1153, 120.9621) },
            { "Pala-Pala Dasmarinas", new PointLatLng(14.2990, 120.9564) },
            { "SM City Dasmarinas", new PointLatLng(14.3017, 120.9558) },
            { "Trece Martires City", new PointLatLng(14.2808, 120.8664) },
            { "PITX Paranaque", new PointLatLng(14.5108, 120.9922) },
            { "Alabang", new PointLatLng(14.4174, 121.0434) }
        };

        public Form1()
        {
            InitializeComponent();

            // --- LAYOUT FIXES ---
            // 1. Sidebar: Lock to Left
            if (panel1 != null)
            {
                panel1.Dock = DockStyle.Left;
                panel1.SendToBack();
            }

            // 2. Main Content: Fill the rest
            if (panel2 != null)
            {
                panel2.Dock = DockStyle.Fill;
                panel2.BringToFront();
            }
            
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            this.Cursor = Cursors.Default;
            this.UseWaitCursor = false;
            if (comboBox1 != null) { comboBox1.Cursor = Cursors.Default; comboBox1.UseWaitCursor = false; }
            if (comboBox2 != null) { comboBox2.Cursor = Cursors.Default; comboBox2.UseWaitCursor = false; }

            RestoreLabelsAndLayout();
            SetupDataGridViews();
            ConnectToDatabase();
        }

        private void RestoreLabelsAndLayout()
        {
            // Window Settings
            this.Height = 850;
            this.Width = 1300;
            this.CenterToScreen();
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;

            // Ensure the TabPage scrolls if content is too long
            if (tabPage1 != null) tabPage1.AutoScroll = true;

            // Reset Text
            if (label1 != null) label1.Text = "Route Details";
            if (label2 != null) label2.Text = "Origin";
            if (label3 != null) label3.Text = "Destination";
            if (btnCalcu != null) btnCalcu.Text = "View Rates";

            // Headers
            if (label5 != null) label5.Text = "Transport Mode";
            if (label6 != null) label6.Text = "Base Fare";
            if (label11 != null) label11.Text = "Rate/km";
            if (label12 != null) label12.Text = "Total Fare";

            if (label13 != null) label13.Text = "Jeepney (Basic)";
            if (label14 != null) label14.Text = "Modern Jeep (AC)";
            if (label15 != null) label15.Text = "Bus (Premium)";

            // Bottom Headers
            if (label26 != null) label26.Text = "Lowest Price";
            if (label27 != null) label27.Text = "Savings\n(Cheap vs Expensive)";
            if (label28 != null) label28.Text = "Our Recommendation";
            label30.Text = "";
            label31.Text = "";
            label32.Text = "";

            // --- BOTTOM TABLE FIX ---
            if (panel4 != null)
            {
                panel4.Dock = DockStyle.Fill;
                panel4.AutoScroll = true; // Enables scrolling if the table is hidden
                panel4.Padding = new Padding(0, 0, 0, 50); // Add bottom padding
            }


            // Visuals
            if (panel1 != null) { panel1.Visible = true; panel1.SendToBack(); }
            if (panel2 != null) { panel2.Visible = true; panel2.BringToFront(); }
            if (panel3 != null && this.Controls.Contains(panel3)) panel3.Visible = false;
        }

        private async void btnCalcu_Click(object sender, EventArgs e)
        {
            

            if (comboBox1.SelectedItem == null || comboBox2.SelectedItem == null) return;

            // Reset Grids
            if (dataGridView1 != null) { dataGridView1.Rows.Clear(); dataGridView1.DefaultCellStyle.BackColor = Color.White; }
            if (dataGridView2 != null) { dataGridView2.Rows.Clear(); dataGridView2.DefaultCellStyle.BackColor = Color.White; }
            if (dataGridView3 != null) { dataGridView3.Rows.Clear(); dataGridView3.DefaultCellStyle.BackColor = Color.White; }
            if (label32 != null) { label32.BackColor = Color.Transparent; label32.Dock = DockStyle.Fill; label32.TextAlign = ContentAlignment.MiddleCenter; }

            string startName = comboBox1.SelectedItem.ToString();
            string endName = comboBox2.SelectedItem.ToString();

            try
            {
                var coords = await GetCoordinates(startName, endName);
                double distance = await ORSHelper.GetRoadDistance(coords.sLat, coords.sLon, coords.eLat, coords.eLon) / 1000.0;
                string d = distance.ToString("F1");

                // Rates
                double baseJ = 13.00, rateJ = 1.80;
                double baseMJ = 15.00, rateMJ = 2.20;
                double baseBus = 15.00, rateBus = 2.65;

                //GMap Logic
                gMapControl1.Overlays.Clear();

                GMapOverlay markersOverlay = new GMapOverlay("markers");
                GMapOverlay routesOverlay = new GMapOverlay("routes");

                // Points
                PointLatLng start = new PointLatLng(coords.sLat, coords.sLon);
                PointLatLng end = new PointLatLng(coords.eLat, coords.eLon);
        
                //Markers
                markersOverlay.Markers.Add(new GMarkerGoogle(start, GMarkerGoogleType.green_pushpin));
                markersOverlay.Markers.Add(new GMarkerGoogle(end, GMarkerGoogleType.red_pushpin));

                // To show in the gmap
                gMapControl1.Overlays.Add(routesOverlay);
                gMapControl1.Overlays.Add(markersOverlay);

                // 7. Snap the camera to show both points
                gMapControl1.ZoomAndCenterMarkers("markers");

                // PASSENGER TYPE CHECK
                var rbStudent = this.Controls.Find("radioButton2", true).FirstOrDefault() as RadioButton;
                if (rbStudent != null && rbStudent.Checked)
                {
                    baseJ = 10.40; rateJ = 1.44;
                    baseMJ = 12.00; rateMJ = 1.76;
                    baseBus = 12.00; rateBus = 2.12;
                }
                panel5.Visible = false; 
                    panel6.Visible = false;
       
                // Fares
                double fareJ = Math.Ceiling(baseJ + rateJ * Math.Max(0, distance - 4));
                double fareMJ = Math.Ceiling(baseMJ + rateMJ * Math.Max(0, distance - 4));
                double fareBus = Math.Ceiling(baseBus + rateBus * Math.Max(0, distance - 4));

                // Populate UI
                if (dataGridView1 != null) dataGridView1.Rows.Add(startName, endName, d, fareJ.ToString("F1"));
                if (label16 != null) label16.Text = baseJ.ToString();
                if (label22 != null) label22.Text = fareJ.ToString("F1");

                if (dataGridView2 != null) dataGridView2.Rows.Add(startName, endName, d, fareMJ.ToString("F1"));
                if (label17 != null) label17.Text = baseMJ.ToString();
                if (label23 != null) label23.Text = fareMJ.ToString("F1");

                if (dataGridView3 != null) dataGridView3.Rows.Add(startName, endName, d, fareBus.ToString("F1"));
                if (label18 != null) label18.Text = baseBus.ToString();
                if (label24 != null) label24.Text = fareBus.ToString("F1");

                // RECOMMENDATION LOGIC
                string recommended = "Modern Jeep";
                string reason = "(Balanced Choice)";

                var rCheap = this.Controls.Find("rbCheap", true).FirstOrDefault() as RadioButton;
                var rComfort = this.Controls.Find("rbComfort", true).FirstOrDefault() as RadioButton;

                if (rCheap != null && rCheap.Checked)
                {
                    reason = "(Lowest Price)";
                    if (fareJ <= fareMJ && fareJ <= fareBus) recommended = "Jeepney";
                    else if (fareMJ <= fareJ && fareMJ <= fareBus) recommended = "Modern Jeep";
                    else recommended = "Bus";
                }
                else if (rComfort != null && rComfort.Checked)
                {
                    recommended = "Bus";
                    reason = "(Best Comfort)";
                }
                else
                {
                    recommended = "Modern Jeep";
                    reason = "(Balanced Choice)";
                }

                // Stats
                double minFare = Math.Min(fareJ, Math.Min(fareMJ, fareBus));
                double maxFare = Math.Max(fareJ, Math.Max(fareMJ, fareBus));
                double saved = maxFare - minFare;

                if (label30 != null) label30.Text = "₱" + minFare.ToString("F1");
                if (label31 != null) label31.Text = "₱" + saved.ToString("F1");

                if (label32 != null)
                {
                    label32.Text = $"{recommended}\n{reason}";
                    label32.BackColor = Color.LightGreen;
                }

                if (recommended == "Jeepney" && dataGridView1 != null) dataGridView1.Rows[0].DefaultCellStyle.BackColor = Color.LightGreen;
                if (recommended == "Modern Jeep" && dataGridView2 != null) dataGridView2.Rows[0].DefaultCellStyle.BackColor = Color.LightGreen;
                if (recommended == "Bus" && dataGridView3 != null) dataGridView3.Rows[0].DefaultCellStyle.BackColor = Color.LightGreen;

                if (tabControl1 != null) tabControl1.SelectedIndex = 0;
                panel5.Visible = false;
                panel6.Visible = false;
            }
            catch (Exception ex)
            {
                panel5.Visible = true;
                panel6.Visible = true;
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        private async Task<(double sLat, double sLon, double eLat, double eLon)> GetCoordinates(string start, string end)
        {
            double sLat = 0, sLon = 0, eLat = 0, eLon = 0;

            if (conn == null || conn.State != ConnectionState.Open)
            {
                return GetFallbackCoordinates(start, end);
            }

            string sql = @"SELECT locationName, ST_Y(geomPoint) AS Latitude, ST_X(geomPoint) AS Longitude 
                           FROM locationPoint WHERE locationName IN (@start, @end)";

            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@start", start);
                cmd.Parameters.AddWithValue("@end", end);
                using (var reader = (MySqlDataReader)await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        string name = reader["locationName"].ToString();
                        if (name == start) { sLat = Convert.ToDouble(reader["Latitude"]); sLon = Convert.ToDouble(reader["Longitude"]); }
                        else { eLat = Convert.ToDouble(reader["Latitude"]); eLon = Convert.ToDouble(reader["Longitude"]); }
                    }
                }
            }
            if (sLat == 0 && sLon == 0 && eLat == 0 && eLon == 0)
            {
                return GetFallbackCoordinates(start, end);
            }

            return (sLat, sLon, eLat, eLon);
        }

        private (double sLat, double sLon, double eLat, double eLon) GetFallbackCoordinates(string start, string end)
        {
            if (!fallbackLocations.TryGetValue(start, out PointLatLng startPoint) ||
                !fallbackLocations.TryGetValue(end, out PointLatLng endPoint))
            {
                throw new InvalidOperationException("Route location data is unavailable. Start MySQL or choose one of the built-in demo locations.");
            }

            return (startPoint.Lat, startPoint.Lng, endPoint.Lat, endPoint.Lng);
        }

        private void SetupDataGridViews()
        {
            var grids = new[] { dataGridView1, dataGridView2, dataGridView3 };
            foreach (var grid in grids)
            {
                if (grid == null) continue;
                grid.Columns.Clear();
                grid.Columns.Add("From", "From");
                grid.Columns.Add("To", "To");
                grid.Columns.Add("Distance", "Distance (km)");
                grid.Columns.Add("Fare", "Fare (₱)");
            }
        }

        private void ConnectToDatabase()
        {
            conn = new MySqlConnection(connStr);
            try
            {
                conn.Open();
                string sql = "SELECT locationName FROM locationPoint";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    comboBox1.Items.Clear();
                    comboBox2.Items.Clear();
                    while (reader.Read())
                    {
                        string name = reader["locationName"].ToString();
                        comboBox1.Items.Add(name);
                        comboBox2.Items.Add(name);
                    }
                }
            }
            catch
            {
                LoadFallbackLocations();
            }
        }

        private void LoadFallbackLocations()
        {
            comboBox1.Items.Clear();
            comboBox2.Items.Clear();

            foreach (string locationName in fallbackLocations.Keys)
            {
                comboBox1.Items.Add(locationName);
                comboBox2.Items.Add(locationName);
            }
        }

        //Check the selection for button enabled
        private void CheckSelection(object sender, EventArgs e)
        {

            if (comboBox1.SelectedIndex != -1 && comboBox2.SelectedIndex != -1 && comboBox1.SelectedIndex != comboBox2.SelectedIndex)
            {
                btnCalcu.Enabled = true;
            } else
            {
                btnCalcu.Enabled = false;


            }
        }
        private void btnCalcu_MouseEnter(object sender, EventArgs e)
        {
            btnCalcu.BackColor = Color.RoyalBlue;
            btnCalcu.ForeColor = Color.White;
        }

        private void btnCalcu_MouseLeave(object sender, EventArgs e)
        {
            btnCalcu.BackColor = Color.LightSteelBlue;
            btnCalcu.ForeColor = Color.Black;
        }
   
        //GMap Loader
        private void gMapControl1_Load(object sender, EventArgs e)
        {
            gMapControl1.MapProvider = GMap.NET.MapProviders.OpenStreetMapProvider.Instance;
         
            GMapProvider.UserAgent = "Fare System";

            gMapControl1.Position = new GMap.NET.PointLatLng(14.3539736, 120.9503435);
            GMap.NET.GMaps.Instance.Mode = GMap.NET.AccessMode.ServerAndCache;
        }

        //Dummy Handlers
        private void rbComfort_CheckedChanged(object sender, EventArgs e){}
        private void rbBalanced_CheckedChanged(object sender, EventArgs e){}
        private void rbCheap_CheckedChanged(object sender, EventArgs e) { }
        private void panel4_Paint(object sender, PaintEventArgs e){}

        private void panel2_Paint(object sender, PaintEventArgs e)
        {

        }

        private void radioButton2_CheckedChanged(object sender, EventArgs e)
        {

        }

        private void radioButton1_CheckedChanged(object sender, EventArgs e)
        {

        }
    }

    // Uses road distance when a private OpenRouteService key is configured.
    // Otherwise, the app falls back to straight-line distance.
    internal static class ORSHelper
    {
        public static async Task<double> GetRoadDistance(double sLat, double sLon, double eLat, double eLon)
        {
            try
            {
                using (HttpClient client = new HttpClient())
                {
                    string apiKey = Environment.GetEnvironmentVariable("OPENROUTESERVICE_API_KEY");
                    if (string.IsNullOrWhiteSpace(apiKey))
                    {
                        return CalculateHaversineDistance(sLat, sLon, eLat, eLon) * 1000;
                    }

                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(apiKey);
                    var body = new { coordinates = new double[][] { new[] { sLon, sLat }, new[] { eLon, eLat } } };
                    var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                    var response = await client.PostAsync("https://api.openrouteservice.org/v2/directions/driving-car/geojson", content);
                    response.EnsureSuccessStatusCode();
                    using (JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
                    {
                        return doc.RootElement.GetProperty("features")[0].GetProperty("properties").GetProperty("summary").GetProperty("distance").GetDouble();
                    }
                }


            }
            catch { return CalculateHaversineDistance(sLat, sLon, eLat, eLon) * 1000; }
        }

        private static double CalculateHaversineDistance(double lat1, double lon1, double lat2, double lon2)
        {
            var R = 6371;
            var dLat = (lat2 - lat1) * Math.PI / 180.0;
            var dLon = (lon2 - lon1) * Math.PI / 180.0;
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }
    }
}
