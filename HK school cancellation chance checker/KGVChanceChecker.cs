using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace KGVChanceChecker
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            if (args.Length > 0 && args[0] == "--diagnostic")
            {
                RunDiagnostic();
                return;
            }
            if (args.Length > 0 && args[0] == "--self-test")
            {
                RunSelfTest();
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        private static void RunDiagnostic()
        {
            WeatherBundle data = WeatherClient.Fetch();
            Prediction prediction = Predictor.Calculate(data);
            Console.WriteLine("Target={0:yyyy-MM-dd}", DateTime.Today.AddDays(1));
            Console.WriteLine("Chance={0}", prediction.Chance);
            Console.WriteLine("Verdict={0}", prediction.Verdict);
            Console.WriteLine("PSR={0}", data.Psr);
            Console.WriteLine("Warnings={0}", data.WarningSummary);
            Console.WriteLine("Forecast={0}", data.ForecastWeather.Replace("\r", " ").Replace("\n", " "));
        }

        private static void RunSelfTest()
        {
            var mild = new WeatherBundle { Psr = "Low", ForecastWeather = "Sunny periods.", ForecastWind = "Light winds." };
            var severe = new WeatherBundle
            {
                Psr = "High",
                ForecastWeather = "Heavy showers with squally thunderstorms.",
                ForecastWind = "Gale force winds.",
                WarningText = "Red Rainstorm Warning Signal"
            };
            Prediction mildResult = Predictor.Calculate(mild);
            Prediction severeResult = Predictor.Calculate(severe);
            if (mildResult.Chance >= 15 || severeResult.Chance < 60)
                throw new InvalidOperationException("Prediction boundary self-test failed.");
            Console.WriteLine("Self-test passed: mild={0}%, severe={1}%", mildResult.Chance, severeResult.Chance);
        }
    }

    internal sealed class MainForm : Form
    {
        private const string HkoApi = "https://data.weather.gov.hk/weatherAPI/opendata/weather.php";
        private const string HkoUrl = "https://www.hko.gov.hk/en/index.html";
        private const string EdbUrl = "https://www.edb.gov.hk/en/sch-admin/admin/about-sch/sch-safety.html";
        private const string EsfUrl = "https://www.esf.edu.hk/";

        private readonly Color Navy = Color.FromArgb(13, 24, 45);
        private readonly Color PanelBlue = Color.FromArgb(22, 36, 61);
        private readonly Color Muted = Color.FromArgb(160, 174, 195);
        private readonly Color Cyan = Color.FromArgb(61, 210, 210);
        private readonly Color White = Color.FromArgb(244, 248, 255);

        private readonly Gauge gauge = new Gauge();
        private readonly Label chanceLabel = new Label();
        private readonly Label verdictLabel = new Label();
        private readonly Label targetLabel = new Label();
        private readonly Label updateLabel = new Label();
        private readonly Label forecastValue = new Label();
        private readonly Label warningValue = new Label();
        private readonly Label rainValue = new Label();
        private readonly Label windValue = new Label();
        private readonly TextBox reasonsBox = new TextBox();
        private readonly Button refreshButton = new Button();
        private readonly Label statusLabel = new Label();

        public MainForm()
        {
            Text = "KGV Tomorrow - School Cancellation Chance";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(980, 650);
            Size = new Size(1120, 730);
            BackColor = Navy;
            ForeColor = White;
            Font = new Font("Segoe UI", 10F);
            Icon = SystemIcons.Information;

            BuildLayout();
            Shown += async delegate { await RefreshDataAsync(); };
        }

        private void BuildLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(28, 22, 28, 22),
                BackColor = Navy,
                ColumnCount = 1,
                RowCount = 4
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Controls.Add(root);

            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 75));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            var titleStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0)
            };
            titleStack.Controls.Add(new Label
            {
                Text = "KGV TOMORROW",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 24F),
                ForeColor = White,
                Margin = new Padding(0)
            });
            targetLabel.Text = "Checking the next Hong Kong school day...";
            targetLabel.AutoSize = true;
            targetLabel.ForeColor = Muted;
            targetLabel.Margin = new Padding(2, 1, 0, 0);
            titleStack.Controls.Add(targetLabel);
            header.Controls.Add(titleStack, 0, 0);

            refreshButton.Text = "Refresh live data";
            StyleButton(refreshButton, Cyan, Color.FromArgb(7, 37, 50));
            refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            refreshButton.Size = new Size(170, 42);
            refreshButton.Click += async delegate { await RefreshDataAsync(); };
            header.Controls.Add(refreshButton, 1, 0);
            root.Controls.Add(header, 0, 0);

            var hero = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 5, 0, 10) };
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 39));
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 61));
            var gaugeCard = MakeCard();
            gaugeCard.Controls.Add(gauge);
            gauge.Dock = DockStyle.Left;
            gauge.Width = 245;
            gauge.Value = 0;

            var chanceStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(235, 50, 12, 0)
            };
            chanceLabel.Text = "--%";
            chanceLabel.Font = new Font("Segoe UI Semibold", 36F);
            chanceLabel.ForeColor = White;
            chanceLabel.AutoSize = true;
            chanceLabel.Margin = new Padding(0);
            verdictLabel.Text = "Waiting for data";
            verdictLabel.Font = new Font("Segoe UI Semibold", 12F);
            verdictLabel.ForeColor = Cyan;
            verdictLabel.AutoSize = true;
            verdictLabel.Margin = new Padding(3, 0, 0, 0);
            chanceStack.Controls.Add(chanceLabel);
            chanceStack.Controls.Add(verdictLabel);
            gaugeCard.Controls.Add(chanceStack);
            hero.Controls.Add(gaugeCard, 0, 0);

            var conditionsCard = MakeCard();
            var conditions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 18), ColumnCount = 2, RowCount = 3
            };
            conditions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            conditions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            conditions.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            conditions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            conditions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            var liveTitle = SectionTitle("LIVE EVIDENCE");
            conditions.Controls.Add(liveTitle, 0, 0);
            conditions.SetColumnSpan(liveTitle, 2);
            conditions.Controls.Add(Metric("Tomorrow's forecast", forecastValue), 0, 1);
            conditions.Controls.Add(Metric("Warnings now", warningValue), 1, 1);
            conditions.Controls.Add(Metric("Significant rain", rainValue), 0, 2);
            conditions.Controls.Add(Metric("Forecast wind", windValue), 1, 2);
            conditionsCard.Controls.Add(conditions);
            hero.Controls.Add(conditionsCard, 1, 0);
            root.Controls.Add(hero, 0, 1);

            var detail = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(0, 6, 0, 6) };
            detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
            detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));

            var reasonsCard = MakeCard();
            var reasonsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 18), RowCount = 2 };
            reasonsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            reasonsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            reasonsLayout.Controls.Add(SectionTitle("WHY THIS SCORE"), 0, 0);
            reasonsBox.Dock = DockStyle.Fill;
            reasonsBox.Multiline = true;
            reasonsBox.ReadOnly = true;
            reasonsBox.BorderStyle = BorderStyle.None;
            reasonsBox.BackColor = PanelBlue;
            reasonsBox.ForeColor = Color.FromArgb(215, 224, 237);
            reasonsBox.Font = new Font("Segoe UI", 10.5F);
            reasonsBox.ScrollBars = ScrollBars.Vertical;
            reasonsBox.Text = "Live factors and official-rule context will appear here.";
            reasonsLayout.Controls.Add(reasonsBox, 0, 1);
            reasonsCard.Controls.Add(reasonsLayout);
            detail.Controls.Add(reasonsCard, 0, 0);

            var rulesCard = MakeCard();
            var rules = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 16),
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true
            };
            rules.Controls.Add(SectionTitle("OFFICIAL RULE CONTEXT"));
            rules.Controls.Add(Rule("T8 or above", "All schools suspend classes."));
            rules.Controls.Add(Rule("Red / Black rain", "ESF schools close if raised before school starts."));
            rules.Controls.Add(Rule("T3", "Secondary schools normally operate."));
            rules.Controls.Add(Rule("Final decision", "Check ESF/KGV messages and EDB announcements."));
            var links = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 8, 0, 0) };
            links.Controls.Add(LinkButton("HKO", HkoUrl));
            links.Controls.Add(LinkButton("EDB rules", EdbUrl));
            links.Controls.Add(LinkButton("ESF", EsfUrl));
            rules.Controls.Add(links);
            rulesCard.Controls.Add(rules);
            detail.Controls.Add(rulesCard, 1, 0);
            root.Controls.Add(detail, 0, 2);

            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            statusLabel.Text = "Ready";
            statusLabel.ForeColor = Muted;
            statusLabel.Anchor = AnchorStyles.Left;
            updateLabel.Text = "Not updated yet";
            updateLabel.ForeColor = Muted;
            updateLabel.TextAlign = ContentAlignment.MiddleRight;
            updateLabel.Dock = DockStyle.Fill;
            footer.Controls.Add(statusLabel, 0, 0);
            footer.Controls.Add(updateLabel, 1, 0);
            root.Controls.Add(footer, 0, 3);
        }

        private async Task RefreshDataAsync()
        {
            refreshButton.Enabled = false;
            refreshButton.Text = "Checking...";
            statusLabel.Text = "Contacting official Hong Kong weather sources...";
            try
            {
                WeatherBundle bundle = await Task.Run(() => WeatherClient.Fetch());
                Prediction prediction = Predictor.Calculate(bundle);
                Render(bundle, prediction);
                statusLabel.Text = "Live official data loaded successfully";
            }
            catch (Exception ex)
            {
                chanceLabel.Text = "--%";
                verdictLabel.Text = "Could not load live data";
                forecastValue.Text = "Unavailable";
                warningValue.Text = "Unavailable";
                rainValue.Text = "Unavailable";
                windValue.Text = "Unavailable";
                reasonsBox.Text = "The app could not reach the Hong Kong Observatory.\r\n\r\n" +
                                  FriendlyError(ex) + "\r\n\r\nCheck your internet connection, then press Refresh.";
                statusLabel.Text = "Offline - no prediction shown";
            }
            finally
            {
                refreshButton.Enabled = true;
                refreshButton.Text = "Refresh live data";
            }
        }

        private void Render(WeatherBundle data, Prediction prediction)
        {
            DateTime target = DateTime.Today.AddDays(1);
            targetLabel.Text = "Prediction for " + target.ToString("dddd, d MMMM yyyy") + " - King George V School";
            gauge.Value = prediction.Chance;
            gauge.Accent = prediction.Color;
            gauge.Invalidate();
            chanceLabel.Text = prediction.Chance + "%";
            verdictLabel.Text = prediction.Verdict;
            verdictLabel.ForeColor = prediction.Color;

            forecastValue.Text = Shorten(data.ForecastWeather, 92);
            warningValue.Text = data.WarningSummary;
            rainValue.Text = String.IsNullOrWhiteSpace(data.Psr) ? "Not stated" : data.Psr;
            windValue.Text = Shorten(data.ForecastWind, 74);

            var text = new StringBuilder();
            foreach (string reason in prediction.Reasons)
                text.AppendLine("•  " + reason).AppendLine();
            text.AppendLine("This is an unofficial estimate, not a closure announcement. Conditions can change quickly overnight.");
            reasonsBox.Text = text.ToString().Trim();

            updateLabel.Text = "HKO update: " + data.UpdateTime.ToString("d MMM, h:mm tt") + " HKT";
        }

        private Panel MakeCard()
        {
            return new Panel { Dock = DockStyle.Fill, BackColor = PanelBlue, Margin = new Padding(6) };
        }

        private Label SectionTitle(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = Cyan,
                Font = new Font("Segoe UI Semibold", 9.5F), Margin = new Padding(0, 0, 0, 8)
            };
        }

        private Control Metric(string name, Label value)
        {
            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0, 4, 10, 2)
            };
            panel.Controls.Add(new Label { Text = name, ForeColor = Muted, AutoSize = true, Margin = new Padding(0) });
            value.Text = "Loading...";
            value.ForeColor = White;
            value.Font = new Font("Segoe UI Semibold", 10.5F);
            value.AutoSize = false;
            value.Size = new Size(270, 48);
            value.Margin = new Padding(0, 4, 0, 0);
            panel.Controls.Add(value);
            return panel;
        }

        private Control Rule(string heading, string body)
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = true, MaximumSize = new Size(340, 0), FlowDirection = FlowDirection.TopDown,
                WrapContents = false, Margin = new Padding(0, 3, 0, 6)
            };
            panel.Controls.Add(new Label
            {
                Text = heading, AutoSize = true, ForeColor = White,
                Font = new Font("Segoe UI Semibold", 10F), Margin = new Padding(0)
            });
            panel.Controls.Add(new Label
            {
                Text = body, AutoSize = true, MaximumSize = new Size(325, 0),
                ForeColor = Muted, Margin = new Padding(0, 1, 0, 0)
            });
            return panel;
        }

        private Button LinkButton(string text, string url)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 30, Margin = new Padding(0, 0, 7, 0) };
            StyleButton(button, Color.FromArgb(45, 65, 92), White);
            button.Click += delegate { OpenUrl(url); };
            return button;
        }

        private static void StyleButton(Button button, Color back, Color fore)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = back;
            button.ForeColor = fore;
            button.Cursor = Cursors.Hand;
            button.Font = new Font("Segoe UI Semibold", 9.5F);
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        private static string Shorten(string value, int max)
        {
            if (String.IsNullOrWhiteSpace(value)) return "Not stated";
            value = value.Replace("\r", " ").Replace("\n", " ");
            return value.Length <= max ? value : value.Substring(0, max - 1).Trim() + "...";
        }

        private static string FriendlyError(Exception ex)
        {
            while (ex.InnerException != null) ex = ex.InnerException;
            return ex.Message;
        }
    }

    internal sealed class Gauge : Control
    {
        public int Value { get; set; }
        public Color Accent { get; set; }

        public Gauge()
        {
            DoubleBuffered = true;
            BackColor = Color.FromArgb(22, 36, 61);
            Accent = Color.FromArgb(61, 210, 210);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int size = Math.Min(180, Math.Min(Width - 34, Height - 34));
            var rect = new Rectangle(28, (Height - size) / 2, size, size);
            using (var track = new Pen(Color.FromArgb(42, 59, 84), 16) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                e.Graphics.DrawArc(track, rect, 135, 270);
            using (var active = new Pen(Accent, 16) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                e.Graphics.DrawArc(active, rect, 135, (float)(270 * Math.Max(0, Math.Min(100, Value)) / 100.0));
            using (var font = new Font("Segoe UI Semibold", 11F))
            using (var brush = new SolidBrush(Color.FromArgb(160, 174, 195)))
            {
                const string caption = "ESTIMATED CHANCE";
                SizeF measured = e.Graphics.MeasureString(caption, font);
                e.Graphics.DrawString(caption, font, brush, rect.Left + (rect.Width - measured.Width) / 2, rect.Top + rect.Height / 2 - 9);
            }
        }
    }

    internal sealed class WeatherBundle
    {
        public string ForecastWeather = "";
        public string ForecastWind = "";
        public string Psr = "";
        public string GeneralSituation = "";
        public string LocalForecast = "";
        public string TropicalCycloneInfo = "";
        public string WarningSummary = "None in force";
        public string WarningText = "";
        public string SpecialTips = "";
        public DateTime UpdateTime = DateTime.Now;
    }

    internal static class WeatherClient
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static WeatherBundle Fetch()
        {
            var result = new WeatherBundle();
            Dictionary<string, object> fnd = Get("fnd");
            Dictionary<string, object> flw = Get("flw");
            Dictionary<string, object> warnings = Get("warnsum");
            Dictionary<string, object> tips = Get("swt");

            object forecastsObject;
            if (!fnd.TryGetValue("weatherForecast", out forecastsObject))
                throw new InvalidOperationException("The HKO forecast did not contain forecast days.");

            List<object> forecasts = ToList(forecastsObject);
            if (forecasts.Count == 0)
                throw new InvalidOperationException("The HKO forecast list was empty.");

            string tomorrowKey = DateTime.Today.AddDays(1).ToString("yyyyMMdd");
            Dictionary<string, object> tomorrow = null;
            foreach (object item in forecasts)
            {
                var day = item as Dictionary<string, object>;
                if (day != null && Text(day, "forecastDate") == tomorrowKey) { tomorrow = day; break; }
            }
            if (tomorrow == null) tomorrow = forecasts[0] as Dictionary<string, object>;
            if (tomorrow == null) throw new InvalidOperationException("Tomorrow's forecast could not be read.");

            result.ForecastWeather = Text(tomorrow, "forecastWeather");
            result.ForecastWind = Text(tomorrow, "forecastWind");
            result.Psr = Text(tomorrow, "PSR");
            result.GeneralSituation = Text(fnd, "generalSituation");
            result.LocalForecast = Text(flw, "forecastDesc");
            result.TropicalCycloneInfo = Text(flw, "tcInfo");
            result.WarningText = FlattenWarnings(warnings);
            result.WarningSummary = String.IsNullOrWhiteSpace(result.WarningText) ? "None in force" : result.WarningText;
            result.SpecialTips = FlattenTips(tips);

            DateTime parsed;
            if (DateTime.TryParse(Text(fnd, "updateTime"), CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                result.UpdateTime = parsed;
            return result;
        }

        private static Dictionary<string, object> Get(string dataType)
        {
            string url = "https://data.weather.gov.hk/weatherAPI/opendata/weather.php?dataType=" + dataType + "&lang=en";
            using (var client = new TimeoutWebClient())
            {
                client.Encoding = Encoding.UTF8;
                client.Headers.Add(HttpRequestHeader.UserAgent, "KGV-Cancellation-Chance-Checker/1.0");
                if (client.Proxy != null)
                    client.Proxy.Credentials = CredentialCache.DefaultCredentials;
                string json = client.DownloadString(url);
                return Json.Deserialize<Dictionary<string, object>>(json);
            }
        }

        private sealed class TimeoutWebClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                request.Timeout = 12000;
                var http = request as HttpWebRequest;
                if (http != null) http.ReadWriteTimeout = 12000;
                return request;
            }
        }

        private static string FlattenWarnings(Dictionary<string, object> data)
        {
            var values = new List<string>();
            foreach (KeyValuePair<string, object> entry in data)
            {
                var warning = entry.Value as Dictionary<string, object>;
                if (warning == null) continue;
                string type = Text(warning, "type");
                string name = Text(warning, "name");
                if (!String.IsNullOrWhiteSpace(type) && name.IndexOf(type, StringComparison.OrdinalIgnoreCase) < 0)
                    values.Add(type + " " + name);
                else if (!String.IsNullOrWhiteSpace(name))
                    values.Add(name);
            }
            return String.Join(", ", values.ToArray());
        }

        private static string FlattenTips(Dictionary<string, object> data)
        {
            object swt;
            if (!data.TryGetValue("swt", out swt)) return "";
            List<object> list = ToList(swt);
            var values = new List<string>();
            foreach (object item in list)
            {
                var tip = item as Dictionary<string, object>;
                if (tip != null) values.Add(Text(tip, "desc"));
            }
            return String.Join(" ", values.ToArray());
        }

        private static List<object> ToList(object value)
        {
            var result = new List<object>();
            var enumerable = value as IEnumerable;
            if (enumerable == null || value is string) return result;
            foreach (object item in enumerable) result.Add(item);
            return result;
        }

        private static string Text(Dictionary<string, object> data, string key)
        {
            object value;
            return data != null && data.TryGetValue(key, out value) && value != null ? Convert.ToString(value) : "";
        }
    }

    internal sealed class Prediction
    {
        public int Chance;
        public string Verdict = "";
        public Color Color;
        public readonly List<string> Reasons = new List<string>();
    }

    internal static class Predictor
    {
        // Transparent heuristic based on official closure triggers and HKO forecast severity.
        public static Prediction Calculate(WeatherBundle data)
        {
            var p = new Prediction();
            int score = 3;
            string all = (data.ForecastWeather + " " + data.ForecastWind + " " + data.GeneralSituation + " " +
                          data.LocalForecast + " " + data.TropicalCycloneInfo + " " + data.WarningText + " " +
                          data.SpecialTips).ToLowerInvariant();
            string forecast = (data.ForecastWeather + " " + data.ForecastWind).ToLowerInvariant();
            string warnings = data.WarningText.ToLowerInvariant();

            int psrPoints = PsrPoints(data.Psr);
            score += psrPoints;
            p.Reasons.Add(String.IsNullOrWhiteSpace(data.Psr)
                ? "HKO has not stated tomorrow's probability of significant rain."
                : "HKO rates tomorrow's probability of significant rain as " + data.Psr + ".");

            if (ContainsAny(forecast, "heavy rain", "heavy showers", "torrential"))
            {
                score += 22;
                p.Reasons.Add("Tomorrow's official forecast explicitly mentions heavy rain or heavy showers.");
            }
            else if (ContainsAny(forecast, "occasional showers", "showers"))
            {
                score += 7;
                p.Reasons.Add("Showers are forecast, but that alone normally does not close a secondary school.");
            }

            if (ContainsAny(forecast, "squally thunderstorm", "severe thunderstorm"))
            {
                score += 10;
                p.Reasons.Add("Squally or severe thunderstorms increase the risk of a pre-school-hours rain warning.");
            }
            else if (forecast.Contains("thunderstorm"))
            {
                score += 5;
                p.Reasons.Add("Thunderstorms appear in tomorrow's forecast.");
            }

            if (ContainsAny(all, "tropical cyclone", "typhoon"))
            {
                score += String.IsNullOrWhiteSpace(data.TropicalCycloneInfo) ? 12 : 30;
                p.Reasons.Add("HKO information refers to tropical-cyclone conditions, the main route to a T8 closure.");
            }

            if (ContainsAny(forecast, "gale", "storm force", "hurricane"))
            {
                score += 28;
                p.Reasons.Add("Forecast winds are at a level associated with serious disruption.");
            }
            else if (ContainsAny(forecast, "strong winds", "force 6", "force 7"))
            {
                score += 10;
                p.Reasons.Add("Strong winds are forecast.");
            }

            if (warnings.Contains("black rain"))
            {
                score = Math.Max(score, 78);
                p.Reasons.Add("A Black Rainstorm Warning is currently in force; overnight persistence matters.");
            }
            else if (warnings.Contains("red rain"))
            {
                score += 22;
                p.Reasons.Add("A Red Rainstorm Warning is currently in force, raising overnight disruption risk.");
            }
            else if (warnings.Contains("amber rain"))
            {
                score += 7;
                p.Reasons.Add("An Amber Rainstorm Warning is currently in force.");
            }

            if (ContainsAny(warnings, "no. 8", "no. 9", "no. 10", "signal 8", "signal 9", "signal 10"))
            {
                score = Math.Max(score, 92);
                p.Reasons.Add("A T8-or-higher signal is currently in force; all schools suspend under EDB rules.");
            }
            else if (ContainsAny(warnings, "no. 3", "signal 3"))
            {
                score += 10;
                p.Reasons.Add("T3 is currently in force, but KGV normally remains open at T3 unless advised otherwise.");
            }

            if (all.Contains("combined effect of strong wind and prolonged rainstorm"))
            {
                score = Math.Max(score, 84);
                p.Reasons.Add("HKO has issued the combined strong-wind and prolonged-rain message used by EDB.");
            }

            score = Math.Max(1, Math.Min(96, score));
            p.Chance = score;
            if (score < 15) { p.Verdict = "Very unlikely"; p.Color = Color.FromArgb(76, 210, 157); }
            else if (score < 35) { p.Verdict = "Unlikely"; p.Color = Color.FromArgb(90, 195, 219); }
            else if (score < 60) { p.Verdict = "Possible - watch updates"; p.Color = Color.FromArgb(247, 190, 78); }
            else if (score < 82) { p.Verdict = "Likely"; p.Color = Color.FromArgb(247, 133, 72); }
            else { p.Verdict = "Very likely"; p.Color = Color.FromArgb(242, 92, 112); }
            return p;
        }

        private static int PsrPoints(string psr)
        {
            switch ((psr ?? "").Trim().ToLowerInvariant())
            {
                case "high": return 24;
                case "medium high": return 15;
                case "medium": return 8;
                case "medium low": return 4;
                case "low": return 1;
                default: return 0;
            }
        }

        private static bool ContainsAny(string text, params string[] terms)
        {
            foreach (string term in terms)
                if (text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
