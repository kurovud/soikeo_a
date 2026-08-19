using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoiKeoApp.Models;
using SoiKeoApp.Crawlers;
using SoiKeoApp.Services;

namespace SoiKeoApp.UI
{
    public partial class MainForm : Form
    {
        private readonly List<IOddsCrawler> _crawlers;
        private readonly MatchAggregator _aggregator;
        private List<MatchOdds> _consolidatedMatches = new List<MatchOdds>();
        
        private System.Windows.Forms.Timer _refreshTimer;
        private bool _isUpdating = false;

        // UI Controls
        private Panel _topPanel;
        private Panel _logPanel;
        private DataGridView _dgvOdds;
        private Label _lblTitle;
        private Label _lblStatus;
        private Button _btnRefresh;
        private CheckBox _chkAutoRefresh;
        private NumericUpDown _numInterval;
        private Label _lblInterval;
        private TextBox _txtProxies;
        private Label _lblProxy;
        private RichTextBox _rtbLogs;
        
        // Filter controls
        private Panel _filterPanel;
        private ComboBox _cboScheduleType;
        private TextBox _txtSearch;

        // Cấu hình live crawlers
        private Button _btnSabaSettings;
        private Button _btnCmdSettings;
        private Button _btnUgSettings;
        private CheckBox _chkUseSaba;
        private CheckBox _chkUseCmd;
        private CheckBox _chkUseUg;
        private Button _btnSabaLog;
        private Button _btnCmdLog;
        private Button _btnUgLog;
        private bool _isSabaInitializing = false;
        private bool _isSabaInitialized = false;
        private Microsoft.Web.WebView2.WinForms.WebView2? _sabaWebView;
        private Microsoft.Web.WebView2.WinForms.WebView2? _cmdWebView;
        private Microsoft.Web.WebView2.WinForms.WebView2? _ugWebView;

        public MainForm()
        {
            InitializeComponent();
            
            _crawlers = new List<IOddsCrawler>
            {
                new SabaCrawler(),
                new CmdCrawler(),
                new UgCrawler()
            };
            
            _aggregator = new MatchAggregator();
            
            SetupCustomLayout();

            var saba = _crawlers[0] as SabaCrawler;
            if (saba != null)
            {
                saba.WebView = _sabaWebView;
            }

            var cmd = _crawlers[1] as CmdCrawler;
            if (cmd != null)
            {
                cmd.WebView = _cmdWebView;
            }

            var ug = _crawlers[2] as UgCrawler;
            if (ug != null)
            {
                ug.WebView = _ugWebView;
            }

            LoadConfig();
            SetupTimer();
            // Load initial mock data and login SABA/CMD/UG after form load if enabled
            this.Load += async (s, e) =>
            {
                if (_chkUseSaba.Checked)
                {
                    await InitializeSabaAsync();
                }
                if (_chkUseCmd.Checked)
                {
                    await InitializeCmdAsync();
                }
                if (_chkUseUg.Checked)
                {
                    await InitializeUgAsync();
                }
                await Task.Run(() => PerformUpdateAsync(true));
            };
        }

        private async Task InitializeCmdAsync()
        {
            var cmdCrawler = _crawlers[1] as CmdCrawler;
            if (cmdCrawler != null)
            {
                Log("Khởi chạy CMD login / webview...");
                try
                {
                    await cmdCrawler.LoginAsync();
                    Log("CMD khởi tạo iframe thành công.");
                }
                catch (Exception ex)
                {
                    Log($"[LỖI CMD INIT] {ex.Message}");
                }
            }
        }

        private async Task InitializeUgAsync()
        {
            var ugCrawler = _crawlers[2] as UgCrawler;
            if (ugCrawler != null)
            {
                Log("Khởi chạy UG login / webview...");
                try
                {
                    await ugCrawler.LoginAsync();
                    Log("UG khởi tạo sảnh thành công.");
                }
                catch (Exception ex)
                {
                    Log($"[LỖI UG INIT] {ex.Message}");
                }
            }
        }

        private async Task InitializeSabaAsync()
        {
            if (_isSabaInitialized || _isSabaInitializing) return;
            _isSabaInitializing = true;

            var sabaCrawler = _crawlers[0] as SabaCrawler;
            if (sabaCrawler != null)
            {
                Log("Khởi chạy SABA login...");
                try
                {
                    await sabaCrawler.LoginAsync();
                    Log("SABA login thành công.");
                    Log($"SabaToken: {(sabaCrawler.SabaToken.Length > 15 ? sabaCrawler.SabaToken.Substring(0, 15) + "..." : sabaCrawler.SabaToken)}");
                    Log($"SabaAccessToken: {(sabaCrawler.SabaAccessToken.Length > 15 ? sabaCrawler.SabaAccessToken.Substring(0, 15) + "..." : sabaCrawler.SabaAccessToken)}");
                    Log($"SabaRt: {sabaCrawler.SabaRt}");
                    Log("Đang kết nối Socket SABA...");
                    var socketTask = sabaCrawler.StartSocketAsync();
                    if (await Task.WhenAny(socketTask, Task.Delay(30000)) == socketTask)
                    {
                        await socketTask;
                        Log("Kết nối Socket SABA thành công.");
                        _isSabaInitialized = true;
                    }
                    else
                    {
                        Log("[CẢNH BÁO] Kết nối Socket SABA quá thời gian (30 giây).");
                    }
                }
                catch (Exception ex)
                {
                    Log($"[LỖI SABA LOGIN/SOCKET] {ex.Message}");
                }
                finally
                {
                    _isSabaInitializing = false;
                }
            }
        }

        private void SetupTimer()
        {
            _refreshTimer = new System.Windows.Forms.Timer();
            _refreshTimer.Interval = (int)_numInterval.Value * 1000;
            _refreshTimer.Tick += async (s, e) => await PerformUpdateAsync(false);
            _refreshTimer.Start();
        }

        private void SetupCustomLayout()
        {
            _sabaWebView = new Microsoft.Web.WebView2.WinForms.WebView2
            {
                Size = new Size(0, 0),
                Visible = false
            };
            this.Controls.Add(_sabaWebView);

            _cmdWebView = new Microsoft.Web.WebView2.WinForms.WebView2
            {
                Size = new Size(0, 0),
                Visible = false
            };
            this.Controls.Add(_cmdWebView);

            _ugWebView = new Microsoft.Web.WebView2.WinForms.WebView2
            {
                Size = new Size(0, 0),
                Visible = false
            };
            this.Controls.Add(_ugWebView);

            this.Text = "Realtime Odds Comparator (SABA, CMD, UG)";
            this.Size = new Size(1300, 850);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(30, 30, 46); // Sleek Dracula theme bg
            this.ForeColor = Color.White;
            this.Font = new Font("Segoe UI", 10, FontStyle.Regular);

            // 1. Top Control Panel
            _topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 120,
                BackColor = Color.FromArgb(43, 45, 66),
                Padding = new Padding(15)
            };

            _lblTitle = new Label
            {
                Text = "REALTIME ODDS COMPARATOR",
                Font = new Font("Segoe UI Semibold", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(239, 35, 60),
                Location = new Point(15, 12),
                AutoSize = true
            };

            _lblStatus = new Label
            {
                Text = "Đang khởi tạo...",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(141, 153, 174),
                Location = new Point(15, 45),
                Size = new Size(400, 20)
            };

            _chkAutoRefresh = new CheckBox
            {
                Text = "Auto Refresh",
                Checked = true,
                Location = new Point(480, 20),
                ForeColor = Color.White,
                Width = 120
            };
            _chkAutoRefresh.CheckedChanged += ChkAutoRefresh_CheckedChanged;

            _lblInterval = new Label
            {
                Text = "Interval (s):",
                Location = new Point(480, 52),
                ForeColor = Color.White,
                AutoSize = true
            };

            _numInterval = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 60,
                Value = 2,
                Location = new Point(560, 48),
                Width = 50,
                BackColor = Color.FromArgb(30, 30, 46),
                ForeColor = Color.White
            };
            _numInterval.ValueChanged += NumInterval_ValueChanged;

            _lblProxy = new Label
            {
                Text = "Proxies (IP:Port, 1 per line):",
                Location = new Point(660, 15),
                ForeColor = Color.White,
                Width = 200
            };

            _txtProxies = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(660, 38),
                Size = new Size(250, 60),
                BackColor = Color.FromArgb(30, 30, 46),
                ForeColor = Color.White,
                Font = new Font("Consolas", 9)
            };
            _txtProxies.TextChanged += TxtProxies_TextChanged;

            _btnRefresh = new Button
            {
                Text = "REFRESH NOW",
                Font = new Font("Segoe UI Semibold", 10, FontStyle.Bold),
                BackColor = Color.FromArgb(239, 35, 60),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(940, 30),
                Size = new Size(130, 45),
                Cursor = Cursors.Hand
            };
            _btnRefresh.FlatAppearance.BorderSize = 0;
            _btnRefresh.Click += async (s, e) => await PerformUpdateAsync(false);

            // Setup checkboxes and gear icon settings buttons
            _chkUseSaba = new CheckBox
            {
                Text = "SABA",
                Checked = true,
                Location = new Point(1100, 12),
                Width = 70,
                ForeColor = Color.White
            };
            _chkUseSaba.CheckedChanged += async (s, e) =>
            {
                if (_chkUseSaba.Checked)
                {
                    Log("Kích hoạt SABA. Đang kết nối...");
                    await InitializeSabaAsync();
                }
                else
                {
                    Log("Đã tắt SABA.");
                }
            };

            _btnSabaSettings = new Button
            {
                Text = "⚙",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(90, 105, 250),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(1180, 10),
                Size = new Size(30, 30),
                Cursor = Cursors.Hand
            };
            _btnSabaSettings.FlatAppearance.BorderSize = 0;
            _btnSabaSettings.Click += (s, e) => ShowSabaSettingsDialog();

            _btnSabaLog = new Button
            {
                Text = "LOG",
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(43, 45, 66),
                ForeColor = Color.FromArgb(0, 255, 127),
                FlatStyle = FlatStyle.Flat,
                Location = new Point(1220, 10),
                Size = new Size(45, 30),
                Cursor = Cursors.Hand
            };
            _btnSabaLog.FlatAppearance.BorderColor = Color.FromArgb(0, 255, 127);
            _btnSabaLog.Click += (s, e) => ShowLogDialog(_crawlers[0]);

            _chkUseCmd = new CheckBox
            {
                Text = "CMD",
                Checked = true,
                Location = new Point(1100, 47),
                Width = 70,
                ForeColor = Color.White
            };

            _btnCmdSettings = new Button
            {
                Text = "⚙",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(250, 90, 180),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(1180, 45),
                Size = new Size(30, 30),
                Cursor = Cursors.Hand
            };
            _btnCmdSettings.FlatAppearance.BorderSize = 0;
            _btnCmdSettings.Click += (s, e) => ShowCmdSettingsDialog();

            _btnCmdLog = new Button
            {
                Text = "LOG",
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(43, 45, 66),
                ForeColor = Color.FromArgb(0, 255, 127),
                FlatStyle = FlatStyle.Flat,
                Location = new Point(1220, 45),
                Size = new Size(45, 30),
                Cursor = Cursors.Hand
            };
            _btnCmdLog.FlatAppearance.BorderColor = Color.FromArgb(0, 255, 127);
            _btnCmdLog.Click += (s, e) => ShowLogDialog(_crawlers[1]);

            _chkUseUg = new CheckBox
            {
                Text = "UG",
                Checked = true,
                Location = new Point(1100, 82),
                Width = 70,
                ForeColor = Color.White
            };
            _chkUseUg.CheckedChanged += async (s, e) =>
            {
                if (_chkUseUg.Checked)
                {
                    Log("Kích hoạt UG. Đang kết nối...");
                    await InitializeUgAsync();
                }
                else
                {
                    Log("Đã tắt UG.");
                }
            };

            _btnUgSettings = new Button
            {
                Text = "⚙",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(240, 180, 50),
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(1180, 80),
                Size = new Size(30, 30),
                Cursor = Cursors.Hand
            };
            _btnUgSettings.FlatAppearance.BorderSize = 0;
            _btnUgSettings.Click += (s, e) => ShowUgSettingsDialog();

            _btnUgLog = new Button
            {
                Text = "LOG",
                Font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(43, 45, 66),
                ForeColor = Color.FromArgb(0, 255, 127),
                FlatStyle = FlatStyle.Flat,
                Location = new Point(1220, 80),
                Size = new Size(45, 30),
                Cursor = Cursors.Hand
            };
            _btnUgLog.FlatAppearance.BorderColor = Color.FromArgb(0, 255, 127);
            _btnUgLog.Click += (s, e) => ShowLogDialog(_crawlers[2]);

            ToolTip toolTip = new ToolTip();
            toolTip.SetToolTip(_btnSabaSettings, "Cấu hình SABA");
            toolTip.SetToolTip(_btnCmdSettings, "Cấu hình CMD");
            toolTip.SetToolTip(_btnUgSettings, "Cấu hình UG");
            toolTip.SetToolTip(_btnSabaLog, "Xem log request/response/socket SABA");
            toolTip.SetToolTip(_btnCmdLog, "Xem log request/response CMD");
            toolTip.SetToolTip(_btnUgLog, "Xem log request/response UG");

            _topPanel.Controls.AddRange(new Control[] {
                _lblTitle, _lblStatus,
                _chkAutoRefresh, _lblInterval, _numInterval,
                _lblProxy, _txtProxies, _btnRefresh,
                _chkUseSaba, _btnSabaSettings, _btnSabaLog,
                _chkUseCmd, _btnCmdSettings, _btnCmdLog,
                _chkUseUg, _btnUgSettings, _btnUgLog
            });

            // 2. DataGridView configuration
            _dgvOdds = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.FromArgb(30, 30, 46),
                ForeColor = Color.Black,
                GridColor = Color.FromArgb(43, 45, 66),
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowTemplate = { Height = 95 },
                ColumnHeadersHeight = 45,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing
            };

            _dgvOdds.DefaultCellStyle.BackColor = Color.FromArgb(43, 45, 66);
            _dgvOdds.DefaultCellStyle.ForeColor = Color.White;
            _dgvOdds.DefaultCellStyle.SelectionBackColor = Color.FromArgb(64, 68, 88);
            _dgvOdds.DefaultCellStyle.SelectionForeColor = Color.White;

            _dgvOdds.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(26, 26, 36);
            _dgvOdds.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            _dgvOdds.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
            _dgvOdds.EnableHeadersVisualStyles = false;

            // Configure Columns
            var colInfo = new DataGridViewTextBoxColumn
            {
                Name = "ColInfo",
                HeaderText = "Giờ / Giải Đấu / Trận Đấu",
                Width = 340,
                DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
            };

            var colHdp = new DataGridViewTextBoxColumn
            {
                Name = "ColHdp",
                HeaderText = "Kèo Chấp Cả Trận (Full Time Handicap)",
                Width = 380,
                DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
            };

            var colOu = new DataGridViewTextBoxColumn
            {
                Name = "ColOu",
                HeaderText = "Tài Xỉu Cả Trận (Full Time Over/Under)",
                Width = 380,
                DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
            };

            var colFh = new DataGridViewTextBoxColumn
            {
                Name = "ColFh",
                HeaderText = "Kèo Hiệp 1 (First Half Handicap & O/U)",
                Width = 440,
                DefaultCellStyle = { WrapMode = DataGridViewTriState.True }
            };

            _dgvOdds.Columns.AddRange(new DataGridViewColumn[] { colInfo, colHdp, colOu, colFh });
            _dgvOdds.CellPainting += DgvOdds_CellPainting;
            _dgvOdds.CellMouseEnter += DgvOdds_CellMouseEnter;
            _dgvOdds.CellMouseLeave += DgvOdds_CellMouseLeave;

            // 3. Log panel
            _logPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 150,
                BackColor = Color.FromArgb(26, 26, 36),
                Padding = new Padding(10)
            };

            var lblLogHeader = new Label
            {
                Text = "REALTIME MONITORING LOGS",
                Font = new Font("Segoe UI Semibold", 9, FontStyle.Bold),
                ForeColor = Color.FromArgb(141, 153, 174),
                Dock = DockStyle.Top,
                Height = 20
            };

            _rtbLogs = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 15, 23),
                ForeColor = Color.FromArgb(0, 255, 127), // Terminal green
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = new Font("Consolas", 9.5f)
            };

            _logPanel.Controls.Add(_rtbLogs);
            _logPanel.Controls.Add(lblLogHeader);

            // 2b. Filter panel
            _filterPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 45,
                BackColor = Color.FromArgb(35, 37, 54),
                Padding = new Padding(10, 5, 10, 5)
            };

            var lblFilterType = new Label
            {
                Text = "Loại Trận:",
                ForeColor = Color.White,
                Location = new Point(15, 12),
                AutoSize = true
            };

            _cboScheduleType = new ComboBox
            {
                Location = new Point(90, 10),
                Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(30, 30, 46),
                ForeColor = Color.White
            };
            _cboScheduleType.Items.AddRange(new object[] { "Tất Cả", "LIVE", "Hôm Nay (Today)", "Sắp Đá (Upcoming)" });
            _cboScheduleType.SelectedIndex = 0;
            _cboScheduleType.SelectedIndexChanged += (s, e) => BindDataGrid();

            var lblSearch = new Label
            {
                Text = "Tìm Đội / Giải:",
                ForeColor = Color.White,
                Location = new Point(260, 12),
                AutoSize = true
            };

            _txtSearch = new TextBox
            {
                Location = new Point(370, 10),
                Width = 250,
                BackColor = Color.FromArgb(30, 30, 46),
                ForeColor = Color.White
            };
            _txtSearch.TextChanged += (s, e) => BindDataGrid();

            _filterPanel.Controls.AddRange(new Control[] { lblFilterType, _cboScheduleType, lblSearch, _txtSearch });

            // Add components to layout
            this.Controls.Add(_dgvOdds);
            this.Controls.Add(_filterPanel);
            this.Controls.Add(_logPanel);
            this.Controls.Add(_topPanel);
        }

        private void SafeInvoke(Action action)
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired)
            {
                if (this.IsHandleCreated)
                {
                    try { this.Invoke(action); } catch { }
                }
            }
            else
            {
                action();
            }
        }

        private void Log(string message)
        {
            SafeInvoke(() =>
            {
                string timestamp = DateTime.Now.ToString("HH:mm:ss");
                string logLine = $"[{timestamp}] {message}\n";
                _rtbLogs.AppendText(logLine);
                _rtbLogs.SelectionStart = _rtbLogs.Text.Length;
                _rtbLogs.ScrollToCaret();

            });
        }

        private async Task PerformUpdateAsync(bool useMock)
        {
            if (_isUpdating) return;
            _isUpdating = true;

            SafeInvoke(() =>
            {
                _lblStatus.Text = "Đang cập nhật dữ liệu từ các sảnh...";
                _lblStatus.ForeColor = Color.FromArgb(255, 183, 3);
                _btnRefresh.Enabled = false;
            });

            var sabaTask = _chkUseSaba.Checked ? FetchWithLogAsync(_crawlers[0], useMock) : Task.FromResult(new List<MatchOdds>());
            var cmdTask = _chkUseCmd.Checked ? FetchWithLogAsync(_crawlers[1], useMock) : Task.FromResult(new List<MatchOdds>());
            var ugTask = _chkUseUg.Checked ? FetchWithLogAsync(_crawlers[2], useMock) : Task.FromResult(new List<MatchOdds>());

            await Task.WhenAll(sabaTask, cmdTask, ugTask);

            var sabaData = sabaTask.Result;
            var cmdData = cmdTask.Result;
            var ugData = ugTask.Result;

            var aggregated = _aggregator.Aggregate(sabaData, cmdData, ugData);
            _consolidatedMatches = aggregated;

            try
            {
                var lines = aggregated.Select(m => $"{m.HomeTeam} - {m.AwayTeam} ({m.Status}): SABA={m.OddsBySource.ContainsKey("SABA")} CMD={m.OddsBySource.ContainsKey("CMD")} UG={m.OddsBySource.ContainsKey("UG")}");
                System.IO.File.WriteAllLines("MainForm_debug.txt", lines);
            }
            catch { }

            SafeInvoke(() =>
            {
                BindDataGrid();
                _lblStatus.Text = $"Đã cập nhật lúc {DateTime.Now:HH:mm:ss}";
                _lblStatus.ForeColor = Color.FromArgb(0, 255, 127);
                _btnRefresh.Enabled = true;
            });

            _isUpdating = false;
        }

        private async Task<List<MatchOdds>> FetchWithLogAsync(IOddsCrawler crawler, bool useMock)
        {
            Log($"Bắt đầu cập nhật từ {crawler.SourceName}...");
            try
            {
                var result = await crawler.FetchOddsAsync(useMock);
                Log($"{crawler.SourceName}: Cập nhật thành công ({result.Count} trận đấu).");
                return result;
            }
            catch (Exception ex)
            {
                Log($"[LỖI] {crawler.SourceName}: {ex.Message}");
                return new List<MatchOdds>();
            }
        }

        private void BindDataGrid()
        {
            if (_cboScheduleType == null || _txtSearch == null) return;

            string filterType = _cboScheduleType.SelectedItem?.ToString() ?? "Tất Cả";
            string searchText = _txtSearch.Text.Trim().ToLower();

            var filtered = _consolidatedMatches.AsEnumerable();

            // 1. Lọc theo loại trận đấu
            if (filterType == "LIVE")
            {
                filtered = filtered.Where(x => x.Status == "Live");
            }
            else if (filterType == "Hôm Nay (Today)")
            {
                filtered = filtered.Where(x => x.Status == "Today");
            }
            else if (filterType == "Sắp Đá (Upcoming)")
            {
                filtered = filtered.Where(x => x.Status == "Upcoming");
            }

            // 2. Lọc theo tìm kiếm đội bóng / giải đấu
            if (!string.IsNullOrEmpty(searchText))
            {
                filtered = filtered.Where(x => 
                    (x.HomeTeam != null && x.HomeTeam.ToLower().Contains(searchText)) ||
                    (x.AwayTeam != null && x.AwayTeam.ToLower().Contains(searchText)) ||
                    (x.League != null && x.League.ToLower().Contains(searchText))
                );
            }

            var filteredList = filtered.ToList();

            // Lưu lại vị trí scroll hiện tại của DataGridView
            int savedScrollRow = -1;
            if (_dgvOdds.Rows.Count > 0 && _dgvOdds.FirstDisplayedScrollingRowIndex >= 0)
            {
                savedScrollRow = _dgvOdds.FirstDisplayedScrollingRowIndex;
            }

            // Bản đồ đối chiếu các dòng hiện tại theo MatchId
            var existingRowMap = new Dictionary<string, DataGridViewRow>();
            var currentRows = _dgvOdds.Rows.Cast<DataGridViewRow>().ToList();

            foreach (var row in currentRows)
            {
                if (row.Tag is MatchOdds m && !string.IsNullOrEmpty(m.MatchId))
                {
                    existingRowMap[m.MatchId] = row;
                }
            }

            var newMatchIds = new HashSet<string>(filteredList.Select(m => m.MatchId));

            // 1. Xóa các dòng không còn trong danh sách mới (kết thúc hoặc bị lọc đi)
            foreach (var row in currentRows)
            {
                if (row.Tag is MatchOdds m && !newMatchIds.Contains(m.MatchId))
                {
                    _dgvOdds.Rows.Remove(row);
                }
            }

            // 2. Cập nhật dữ liệu đè lên dòng cũ hoặc thêm dòng mới
            foreach (var match in filteredList)
            {
                if (existingRowMap.TryGetValue(match.MatchId, out var existingRow))
                {
                    existingRow.Tag = match; // Ghi đè dữ liệu mới
                }
                else
                {
                    int rowIndex = _dgvOdds.Rows.Add();
                    _dgvOdds.Rows[rowIndex].Tag = match;
                }
            }

            // 3. Khôi phục vị trí scroll cũ nếu hợp lệ
            if (savedScrollRow >= 0 && savedScrollRow < _dgvOdds.Rows.Count)
            {
                try
                {
                    _dgvOdds.FirstDisplayedScrollingRowIndex = savedScrollRow;
                }
                catch { }
            }

            _dgvOdds.Invalidate();
        }

        // Custom Paint for Grid Cells
        private void DgvOdds_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            var match = _dgvOdds.Rows[e.RowIndex].Tag as MatchOdds;
            if (match == null) return;

            // Xử lý vẽ thủ công cho các cột
            e.PaintBackground(e.CellBounds, true);

            using (Brush textBrush = new SolidBrush(Color.White))
            using (Brush headerBrush = new SolidBrush(Color.FromArgb(141, 153, 174)))
            using (Brush sabaBrush = new SolidBrush(Color.FromArgb(58, 134, 255)))
            using (Brush cmdBrush = new SolidBrush(Color.FromArgb(251, 86, 196)))
            using (Brush ugBrush = new SolidBrush(Color.FromArgb(255, 190, 11)))
            {
                var fontBold = new Font(this.Font, FontStyle.Bold);
                var fontItalic = new Font(this.Font.FontFamily, 9, FontStyle.Italic);
                var fontRegular = this.Font;

                if (e.ColumnIndex == 0) // Thông tin trận đấu
                {
                    string infoLine = string.IsNullOrEmpty(match.MatchTime) || match.MatchTime == "LIVE" 
                        ? match.League 
                        : $"[{match.MatchTime}]  {match.League}";
                    string teamsLine = $"{match.HomeTeam} - {match.AwayTeam}";

                    e.Graphics.DrawString(infoLine, fontItalic, headerBrush, e.CellBounds.X + 8, e.CellBounds.Y + 10);
                    e.Graphics.DrawString(teamsLine, fontBold, textBrush, e.CellBounds.X + 8, e.CellBounds.Y + 32);

                    if (match.Status == "Live")
                    {
                        using (Brush statusBrush = new SolidBrush(Color.FromArgb(239, 35, 60)))
                        {
                            e.Graphics.DrawString("LIVE", fontBold, statusBrush, e.CellBounds.X + 8, e.CellBounds.Y + 60);
                        }
                    }
                }
                else if (e.ColumnIndex == 1) // Kèo chấp FT
                {
                    DrawOddsFT(e, match, fontRegular, fontBold, sabaBrush, cmdBrush, ugBrush, isHandicap: true);
                }
                else if (e.ColumnIndex == 2) // Tài xỉu FT
                {
                    DrawOddsFT(e, match, fontRegular, fontBold, sabaBrush, cmdBrush, ugBrush, isHandicap: false);
                }
                else if (e.ColumnIndex == 3) // Hiệp 1
                {
                    DrawOddsFH(e, match, fontRegular, fontBold, sabaBrush, cmdBrush, ugBrush);
                }
            }

            e.Handled = true;
        }

        private void DrawOddsFT(DataGridViewCellPaintingEventArgs e, MatchOdds match, Font fontRegular, Font fontBold, Brush sabaBrush, Brush cmdBrush, Brush ugBrush, bool isHandicap)
        {
            string[] sources = { "SABA", "CMD", "UG" };
            Brush[] sourceBrushes = { sabaBrush, cmdBrush, ugBrush };

            // Tìm kèo tốt nhất để tô màu
            decimal? sabaHomeVal = match.OddsBySource.TryGetValue("SABA", out var saba) ? (isHandicap ? saba.HomeValue : saba.OverValue) : null;
            decimal? cmdHomeVal = match.OddsBySource.TryGetValue("CMD", out var cmd) ? (isHandicap ? cmd.HomeValue : cmd.OverValue) : null;
            decimal? ugHomeVal = match.OddsBySource.TryGetValue("UG", out var ug) ? (isHandicap ? ug.HomeValue : ug.OverValue) : null;

            decimal? sabaAwayVal = match.OddsBySource.TryGetValue("SABA", out saba) ? (isHandicap ? saba.AwayValue : saba.UnderValue) : null;
            decimal? cmdAwayVal = match.OddsBySource.TryGetValue("CMD", out cmd) ? (isHandicap ? cmd.AwayValue : cmd.UnderValue) : null;
            decimal? ugAwayVal = match.OddsBySource.TryGetValue("UG", out ug) ? (isHandicap ? ug.AwayValue : ug.UnderValue) : null;

            string bestHomeSource = OddsHelper.GetBestSource(sabaHomeVal, cmdHomeVal, ugHomeVal);
            string bestAwaySource = OddsHelper.GetBestSource(sabaAwayVal, cmdAwayVal, ugAwayVal);

            int startY = 8;
            for (int i = 0; i < sources.Length; i++)
            {
                string src = sources[i];
                var brush = sourceBrushes[i];

                string line = "-";
                decimal? homeValue = null;
                decimal? awayValue = null;

                if (match.OddsBySource.TryGetValue(src, out var odds))
                {
                    line = isHandicap ? odds.HandicapLine : odds.OverUnderLine;
                    homeValue = isHandicap ? odds.HomeValue : odds.OverValue;
                    awayValue = isHandicap ? odds.AwayValue : odds.UnderValue;
                }

                if (string.IsNullOrEmpty(line)) line = "-";

                // Vẽ tên sảnh
                e.Graphics.DrawString($"{src}:", fontBold, brush, e.CellBounds.X + 8, e.CellBounds.Y + startY);

                // Vẽ Handicap / OU Line
                string lineText = $"[{line}]";
                e.Graphics.DrawString(lineText, fontRegular, Brushes.LightGray, e.CellBounds.X + 58, e.CellBounds.Y + startY);

                // Vẽ tỷ lệ Home (hoặc Over)
                string homeText = isHandicap ? "Chủ: " : "Tài: ";
                string homeOddsFormatted = OddsHelper.FormatOdds(homeValue);
                e.Graphics.DrawString(homeText, fontRegular, Brushes.White, e.CellBounds.X + 130, e.CellBounds.Y + startY);

                bool isBestHome = src == bestHomeSource && homeValue.HasValue && homeValue.Value >= 0;
                Brush homeOddsBrush = isBestHome ? Brushes.LightGreen : (homeValue < 0 ? Brushes.LightPink : Brushes.White);
                Font homeFont = isBestHome ? fontBold : fontRegular;
                
                e.Graphics.DrawString(homeOddsFormatted, homeFont, homeOddsBrush, e.CellBounds.X + 175, e.CellBounds.Y + startY);

                // Vẽ tỷ lệ Away (hoặc Under)
                string awayText = isHandicap ? "Khách: " : "Xỉu: ";
                string awayOddsFormatted = OddsHelper.FormatOdds(awayValue);
                e.Graphics.DrawString(awayText, fontRegular, Brushes.White, e.CellBounds.X + 250, e.CellBounds.Y + startY);

                bool isBestAway = src == bestAwaySource && awayValue.HasValue && awayValue.Value >= 0;
                Brush awayOddsBrush = isBestAway ? Brushes.LightGreen : (awayValue < 0 ? Brushes.LightPink : Brushes.White);
                Font awayFont = isBestAway ? fontBold : fontRegular;

                e.Graphics.DrawString(awayOddsFormatted, awayFont, awayOddsBrush, e.CellBounds.X + 305, e.CellBounds.Y + startY);

                startY += 28;
            }
        }

        private void DrawOddsFH(DataGridViewCellPaintingEventArgs e, MatchOdds match, Font fontRegular, Font fontBold, Brush sabaBrush, Brush cmdBrush, Brush ugBrush)
        {
            string[] sources = { "SABA", "CMD", "UG" };
            Brush[] sourceBrushes = { sabaBrush, cmdBrush, ugBrush };

            // So sánh tìm kèo FH tốt nhất
            decimal? sabaHomeVal = match.OddsBySource.TryGetValue("SABA", out var saba) ? saba.FhHomeValue : null;
            decimal? cmdHomeVal = match.OddsBySource.TryGetValue("CMD", out var cmd) ? cmd.FhHomeValue : null;
            decimal? ugHomeVal = match.OddsBySource.TryGetValue("UG", out var ug) ? ug.FhHomeValue : null;

            decimal? sabaOverVal = match.OddsBySource.TryGetValue("SABA", out saba) ? saba.FhOverValue : null;
            decimal? cmdOverVal = match.OddsBySource.TryGetValue("CMD", out cmd) ? cmd.FhOverValue : null;
            decimal? ugOverVal = match.OddsBySource.TryGetValue("UG", out ug) ? ug.FhOverValue : null;

            string bestHomeSource = OddsHelper.GetBestSource(sabaHomeVal, cmdHomeVal, ugHomeVal);
            string bestOverSource = OddsHelper.GetBestSource(sabaOverVal, cmdOverVal, ugOverVal);

            int startY = 8;
            for (int i = 0; i < sources.Length; i++)
            {
                string src = sources[i];
                var brush = sourceBrushes[i];

                string hdpLine = "-";
                string ouLine = "-";
                decimal? homeValue = null;
                decimal? overValue = null;

                if (match.OddsBySource.TryGetValue(src, out var odds))
                {
                    hdpLine = odds.FhHandicapLine ?? "-";
                    ouLine = odds.FhOverUnderLine ?? "-";
                    homeValue = odds.FhHomeValue;
                    overValue = odds.FhOverValue;
                }

                // Vẽ tên sảnh
                e.Graphics.DrawString($"{src}:", fontBold, brush, e.CellBounds.X + 8, e.CellBounds.Y + startY);

                // Vẽ HDP Hiệp 1
                string hdpText = $"HDP:[{hdpLine}]";
                e.Graphics.DrawString(hdpText, fontRegular, Brushes.LightGray, e.CellBounds.X + 58, e.CellBounds.Y + startY);
                
                string homeOddsFormatted = OddsHelper.FormatOdds(homeValue);
                bool isBestHome = src == bestHomeSource && homeValue.HasValue && homeValue.Value >= 0;
                Brush homeOddsBrush = isBestHome ? Brushes.LightGreen : (homeValue < 0 ? Brushes.LightPink : Brushes.White);
                Font homeFont = isBestHome ? fontBold : fontRegular;
                
                e.Graphics.DrawString(homeOddsFormatted, homeFont, homeOddsBrush, e.CellBounds.X + 160, e.CellBounds.Y + startY);

                // Vẽ O/U Hiệp 1
                string ouText = $"O/U:[{ouLine}]";
                e.Graphics.DrawString(ouText, fontRegular, Brushes.LightGray, e.CellBounds.X + 230, e.CellBounds.Y + startY);

                string overOddsFormatted = OddsHelper.FormatOdds(overValue);
                bool isBestOver = src == bestOverSource && overValue.HasValue && overValue.Value >= 0;
                Brush overOddsBrush = isBestOver ? Brushes.LightGreen : (overValue < 0 ? Brushes.LightPink : Brushes.White);
                Font overFont = isBestOver ? fontBold : fontRegular;

                e.Graphics.DrawString(overOddsFormatted, overFont, overOddsBrush, e.CellBounds.X + 335, e.CellBounds.Y + startY);

                startY += 28;
            }
        }

        private void ChkAutoRefresh_CheckedChanged(object sender, EventArgs e)
        {
            if (_chkAutoRefresh.Checked)
            {
                _refreshTimer.Start();
                Log("Đã bật tự động cập nhật.");
            }
            else
            {
                _refreshTimer.Stop();
                Log("Đã tắt tự động cập nhật.");
            }
        }

        private void NumInterval_ValueChanged(object sender, EventArgs e)
        {
            _refreshTimer.Interval = (int)_numInterval.Value * 1000;
            Log($"Thời gian tự động cập nhật chuyển sang: {_numInterval.Value} giây.");
        }

        private void TxtProxies_TextChanged(object sender, EventArgs e)
        {
            var lines = _txtProxies.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                                      .Select(l => l.Trim())
                                      .Where(l => !string.IsNullOrEmpty(l))
                                      .ToList();
            BaseCrawler.ProxyList = lines;
            Log($"Cập nhật danh sách Proxy: {lines.Count} proxy đã tải.");
        }

        private OddsPopupForm _activePopupForm = null;

        private void DgvOdds_CellMouseEnter(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            var match = _dgvOdds.Rows[e.RowIndex].Tag as MatchOdds;
            if (match == null) return;

            CloseActivePopup();

            _activePopupForm = new OddsPopupForm(match);
            _activePopupForm.StartPosition = FormStartPosition.Manual;
            
            // Lấy toạ độ tuyệt đối trên màn hình của vùng hiển thị MainForm
            Point formScreenPoint = this.PointToScreen(Point.Empty);
            int popupX = formScreenPoint.X + (this.ClientSize.Width - _activePopupForm.Width) / 2;
            int popupY = formScreenPoint.Y + (this.ClientSize.Height - _activePopupForm.Height) / 2;

            _activePopupForm.Location = new Point(popupX, popupY);
            ShowWindowWithoutActivation(_activePopupForm);
        }

        private void DgvOdds_CellMouseLeave(object sender, DataGridViewCellEventArgs e)
        {
            CloseActivePopup();
        }

        private void CloseActivePopup()
        {
            if (_activePopupForm != null)
            {
                try
                {
                    _activePopupForm.Close();
                    _activePopupForm.Dispose();
                }
                catch { }
                _activePopupForm = null;
            }
        }

        private static void ShowWindowWithoutActivation(Form form)
        {
            form.Show();
        }

        private void ShowSabaSettingsDialog()
        {
            var sabaCrawler = _crawlers[0] as SabaCrawler;
            if (sabaCrawler == null) return;

            using (var form = new Form())
            {
                form.Text = "SABA Crawler Configuration";
                form.Size = new Size(400, 180);
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.BackColor = Color.FromArgb(30, 30, 46);
                form.ForeColor = Color.White;

                var lblApi = new Label { Text = "Target URL:", Location = new Point(20, 30), Width = 100, ForeColor = Color.White };
                var txtApi = new TextBox { Text = sabaCrawler.ApiUrl, Location = new Point(130, 30), Width = 230, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White };

                var btnSave = new Button
                {
                    Text = "SAVE",
                    DialogResult = DialogResult.OK,
                    Location = new Point(130, 80),
                    Width = 100,
                    Height = 35,
                    BackColor = Color.FromArgb(0, 255, 127),
                    ForeColor = Color.Black,
                    FlatStyle = FlatStyle.Flat
                };
                btnSave.FlatAppearance.BorderSize = 0;

                var btnCancel = new Button
                {
                    Text = "CANCEL",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(240, 80),
                    Width = 100,
                    Height = 35,
                    BackColor = Color.FromArgb(239, 35, 60),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnCancel.FlatAppearance.BorderSize = 0;

                form.Controls.AddRange(new Control[] { lblApi, txtApi, btnSave, btnCancel });
                form.AcceptButton = btnSave;
                form.CancelButton = btnCancel;

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    sabaCrawler.ApiUrl = txtApi.Text.Trim();
                    Log("Đã lưu cấu hình SABA.");
                    SaveConfig();
                }
            }
        }

        private void ShowCmdSettingsDialog()
        {
            var cmdCrawler = _crawlers[1] as CmdCrawler;
            if (cmdCrawler == null) return;

            using (var form = new Form())
            {
                form.Text = "CMD Crawler Configuration";
                form.Size = new Size(440, 260);
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.BackColor = Color.FromArgb(30, 30, 46);
                form.ForeColor = Color.White;

                var lblUrl = new Label { Text = "Target URL:", Location = new Point(20, 20), Width = 100, ForeColor = Color.White };
                var txtUrl = new TextBox { Text = cmdCrawler.TargetUrl, Location = new Point(130, 20), Width = 260, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White };

                var lblUser = new Label { Text = "Username:", Location = new Point(20, 60), Width = 100, ForeColor = Color.White };
                var txtUser = new TextBox { Text = cmdCrawler.Username, Location = new Point(130, 60), Width = 260, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White };

                var lblPass = new Label { Text = "Password:", Location = new Point(20, 100), Width = 100, ForeColor = Color.White };
                var txtPass = new TextBox { Text = cmdCrawler.Password, Location = new Point(130, 100), Width = 260, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White, UseSystemPasswordChar = true };

                var btnSave = new Button
                {
                    Text = "SAVE",
                    DialogResult = DialogResult.OK,
                    Location = new Point(150, 160),
                    Width = 100,
                    Height = 35,
                    BackColor = Color.FromArgb(0, 255, 127),
                    ForeColor = Color.Black,
                    FlatStyle = FlatStyle.Flat
                };
                btnSave.FlatAppearance.BorderSize = 0;

                var btnCancel = new Button
                {
                    Text = "CANCEL",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(270, 160),
                    Width = 100,
                    Height = 35,
                    BackColor = Color.FromArgb(239, 35, 60),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnCancel.FlatAppearance.BorderSize = 0;

                form.Controls.AddRange(new Control[] { lblUrl, txtUrl, lblUser, txtUser, lblPass, txtPass, btnSave, btnCancel });
                form.AcceptButton = btnSave;
                form.CancelButton = btnCancel;

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    cmdCrawler.TargetUrl = txtUrl.Text.Trim();
                    cmdCrawler.Username = txtUser.Text.Trim();
                    cmdCrawler.Password = txtPass.Text.Trim();
                    Log("Đã lưu cấu hình CMD.");
                    SaveConfig();
                }
            }
        }

        private void ShowUgSettingsDialog()
        {
            var ugCrawler = _crawlers[2] as UgCrawler;
            if (ugCrawler == null) return;

            using (var form = new Form())
            {
                form.Text = "UG Crawler Configuration";
                form.Size = new Size(440, 260);
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.BackColor = Color.FromArgb(30, 30, 46);
                form.ForeColor = Color.White;

                var lblUrl = new Label { Text = "Target URL:", Location = new Point(20, 20), Width = 100, ForeColor = Color.White };
                var txtUrl = new TextBox { Text = ugCrawler.TargetUrl, Location = new Point(130, 20), Width = 260, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White };

                var lblUser = new Label { Text = "Username:", Location = new Point(20, 60), Width = 100, ForeColor = Color.White };
                var txtUser = new TextBox { Text = ugCrawler.Username, Location = new Point(130, 60), Width = 260, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White };

                var lblPass = new Label { Text = "Password:", Location = new Point(20, 100), Width = 100, ForeColor = Color.White };
                var txtPass = new TextBox { Text = ugCrawler.Password, Location = new Point(130, 100), Width = 260, BackColor = Color.FromArgb(43, 45, 66), ForeColor = Color.White, UseSystemPasswordChar = true };

                var btnSave = new Button
                {
                    Text = "SAVE",
                    DialogResult = DialogResult.OK,
                    Location = new Point(150, 160),
                    Width = 100,
                    Height = 35,
                    BackColor = Color.FromArgb(0, 255, 127),
                    ForeColor = Color.Black,
                    FlatStyle = FlatStyle.Flat
                };
                btnSave.FlatAppearance.BorderSize = 0;

                var btnCancel = new Button
                {
                    Text = "CANCEL",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(270, 160),
                    Width = 100,
                    Height = 35,
                    BackColor = Color.FromArgb(239, 35, 60),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnCancel.FlatAppearance.BorderSize = 0;

                form.Controls.AddRange(new Control[] { lblUrl, txtUrl, lblUser, txtUser, lblPass, txtPass, btnSave, btnCancel });
                form.AcceptButton = btnSave;
                form.CancelButton = btnCancel;

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    ugCrawler.TargetUrl = txtUrl.Text.Trim();
                    ugCrawler.Username = txtUser.Text.Trim();
                    ugCrawler.Password = txtPass.Text.Trim();
                    Log("Đã lưu cấu hình UG.");
                    SaveConfig();
                }
            }
        }

        private void ShowLogDialog(IOddsCrawler crawler)
        {
            using (var form = new Form())
            {
                form.Text = $"{crawler.SourceName} Live Monitoring Logs";
                form.Size = new Size(800, 500);
                form.FormBorderStyle = FormBorderStyle.Sizable;
                form.StartPosition = FormStartPosition.CenterParent;
                form.BackColor = Color.FromArgb(30, 30, 46);
                form.ForeColor = Color.White;

                var rtb = new RichTextBox
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(15, 15, 23),
                    ForeColor = Color.FromArgb(0, 255, 127),
                    Font = new Font("Consolas", 10),
                    ReadOnly = true,
                    BorderStyle = BorderStyle.None
                };

                lock (crawler.Logs)
                {
                    rtb.Text = string.Join(Environment.NewLine, crawler.Logs);
                }

                rtb.SelectionStart = rtb.Text.Length;
                rtb.ScrollToCaret();

                var timer = new System.Windows.Forms.Timer { Interval = 1000 };
                timer.Tick += (s, e) =>
                {
                    if (form.IsDisposed) return;
                    lock (crawler.Logs)
                    {
                        string currentText = string.Join(Environment.NewLine, crawler.Logs);
                        if (rtb.Text != currentText)
                        {
                            rtb.Text = currentText;
                            rtb.SelectionStart = rtb.Text.Length;
                            rtb.ScrollToCaret();
                        }
                    }
                };
                form.Load += (s, e) => timer.Start();
                form.FormClosed += (s, e) => { timer.Stop(); timer.Dispose(); };

                form.Controls.Add(rtb);
                form.ShowDialog(this);
            }
        }

        private void SaveConfig()
        {
            try
            {
                var saba = _crawlers[0] as SabaCrawler;
                var cmd = _crawlers[1] as CmdCrawler;
                var ug = _crawlers[2] as UgCrawler;

                var config = new AppConfig
                {
                    SabaApiUrl = saba?.ApiUrl,
                    SabaSocketUrl = saba?.SocketUrl,
                    SabaToken = saba?.Token,
                    SabaGid = saba?.Gid,
                    CmdTargetUrl = cmd?.TargetUrl,
                    CmdUsername = cmd?.Username,
                    CmdPassword = cmd?.Password,
                    CmdCookie = cmd?.CookieHeader,
                    UgTargetUrl = ug?.TargetUrl,
                    UgUsername = ug?.Username,
                    UgPassword = ug?.Password,
                    UgCookie = ug?.CookieHeader
                };

                string json = Newtonsoft.Json.JsonConvert.SerializeObject(config, Newtonsoft.Json.Formatting.Indented);
                System.IO.File.WriteAllText("config.json", json);
                Log("Đã lưu cấu hình ra file config.json.");
            }
            catch (Exception ex)
            {
                Log($"[Lỗi lưu cấu hình] {ex.Message}");
            }
        }

        private void LoadConfig()
        {
            try
            {
                if (System.IO.File.Exists("config.json"))
                {
                    string json = System.IO.File.ReadAllText("config.json");
                    var config = Newtonsoft.Json.JsonConvert.DeserializeObject<AppConfig>(json);
                    if (config != null)
                    {
                        var saba = _crawlers[0] as SabaCrawler;
                        var cmd = _crawlers[1] as CmdCrawler;
                        var ug = _crawlers[2] as UgCrawler;

                        if (saba != null)
                        {
                            if (!string.IsNullOrEmpty(config.SabaApiUrl)) saba.ApiUrl = config.SabaApiUrl;
                            if (!string.IsNullOrEmpty(config.SabaSocketUrl)) saba.SocketUrl = config.SabaSocketUrl;
                            if (!string.IsNullOrEmpty(config.SabaToken)) { saba.Token = config.SabaToken; saba.AuthToken = config.SabaToken; }
                            if (!string.IsNullOrEmpty(config.SabaGid)) saba.Gid = config.SabaGid;
                        }
                        if (cmd != null)
                        {
                            if (!string.IsNullOrEmpty(config.CmdTargetUrl)) cmd.TargetUrl = config.CmdTargetUrl;
                            if (!string.IsNullOrEmpty(config.CmdUsername)) cmd.Username = config.CmdUsername;
                            if (!string.IsNullOrEmpty(config.CmdPassword)) cmd.Password = config.CmdPassword;
                            if (!string.IsNullOrEmpty(config.CmdCookie)) cmd.CookieHeader = config.CmdCookie;
                        }
                        if (ug != null)
                        {
                            if (!string.IsNullOrEmpty(config.UgTargetUrl)) ug.TargetUrl = config.UgTargetUrl;
                            if (!string.IsNullOrEmpty(config.UgUsername)) ug.Username = config.UgUsername;
                            if (!string.IsNullOrEmpty(config.UgPassword)) ug.Password = config.UgPassword;
                            if (!string.IsNullOrEmpty(config.UgCookie)) ug.CookieHeader = config.UgCookie;
                        }
                        Log("Đã tải cấu hình từ file config.json.");
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"[Lỗi tải cấu hình] {ex.Message}");
            }
        }
    }

    public class OddsPopupForm : Form
    {
        private readonly MatchOdds _match;

        public OddsPopupForm(MatchOdds match)
        {
            _match = match;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.BackColor = Color.FromArgb(30, 30, 46);
            this.ForeColor = Color.White;
            this.Font = new Font("Segoe UI", 10f);
            this.Size = new Size(720, 210);
            this.DoubleBuffered = true;
            this.Padding = new Padding(12);
            this.Paint += OddsPopupForm_Paint;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams baseParams = base.CreateParams;
                const int WS_EX_NOACTIVATE = 0x08000000;
                baseParams.ExStyle |= WS_EX_NOACTIVATE;
                return baseParams;
            }
        }

        private void OddsPopupForm_Paint(object sender, PaintEventArgs e)
        {
            using (var borderPen = new Pen(Color.FromArgb(239, 35, 60), 2))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, this.Width - 1, this.Height - 1);
            }

            using (var titleFont = new Font("Segoe UI", 11.5f, FontStyle.Bold))
            using (var sectionFont = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (var subBrush = new SolidBrush(Color.FromArgb(141, 153, 174)))
            {
                string matchTitle = $"{_match.HomeTeam} - {_match.AwayTeam}";
                e.Graphics.DrawString(matchTitle, titleFont, Brushes.White, 20, 14);
                e.Graphics.DrawString(_match.League, this.Font, subBrush, 20, 38);

                // Draw Table Headers (khoảng cách rộng rãi, rõ ràng)
                e.Graphics.DrawString("Sảnh", sectionFont, subBrush, 20, 70);
                e.Graphics.DrawString("FT HDP", sectionFont, subBrush, 100, 70);
                e.Graphics.DrawString("FT O/U", sectionFont, subBrush, 250, 70);
                e.Graphics.DrawString("FT 1X2", sectionFont, subBrush, 400, 70);
                e.Graphics.DrawString("1H 1X2", sectionFont, subBrush, 550, 70);

                string[] sources = { "SABA", "CMD", "UG" };
                int y = 98;
                foreach (var src in sources)
                {
                    Color srcColor = Color.White;
                    if (src == "SABA") srcColor = Color.FromArgb(58, 134, 255);
                    else if (src == "CMD") srcColor = Color.FromArgb(251, 86, 196);
                    else if (src == "UG") srcColor = Color.FromArgb(255, 190, 11);

                    using (var srcBrush = new SolidBrush(srcColor))
                    {
                        e.Graphics.DrawString(src, sectionFont, srcBrush, 20, y);
                    }
                    
                    if (_match.OddsBySource.TryGetValue(src, out var odds))
                    {
                        string hdp = string.IsNullOrEmpty(odds.HandicapLine) ? "-" : $"{odds.HandicapLine} ({OddsHelper.FormatOdds(odds.HomeValue)}/{OddsHelper.FormatOdds(odds.AwayValue)})";
                        e.Graphics.DrawString(hdp, this.Font, Brushes.White, 100, y);

                        string ou = string.IsNullOrEmpty(odds.OverUnderLine) ? "-" : $"{odds.OverUnderLine} ({OddsHelper.FormatOdds(odds.OverValue)}/{OddsHelper.FormatOdds(odds.UnderValue)})";
                        e.Graphics.DrawString(ou, this.Font, Brushes.White, 250, y);

                        string ft1x2 = (odds.Ft1X2Home.HasValue) ? $"{OddsHelper.FormatOdds(odds.Ft1X2Home)}/{OddsHelper.FormatOdds(odds.Ft1X2Draw)}/{OddsHelper.FormatOdds(odds.Ft1X2Away)}" : "-";
                        e.Graphics.DrawString(ft1x2, this.Font, Brushes.White, 400, y);

                        string fh1x2 = (odds.Fh1X2Home.HasValue) ? $"{OddsHelper.FormatOdds(odds.Fh1X2Home)}/{OddsHelper.FormatOdds(odds.Fh1X2Draw)}/{OddsHelper.FormatOdds(odds.Fh1X2Away)}" : "-";
                        e.Graphics.DrawString(fh1x2, this.Font, Brushes.White, 550, y);
                    }
                    else
                    {
                        e.Graphics.DrawString("-", this.Font, subBrush, 100, y);
                        e.Graphics.DrawString("-", this.Font, subBrush, 250, y);
                        e.Graphics.DrawString("-", this.Font, subBrush, 400, y);
                        e.Graphics.DrawString("-", this.Font, subBrush, 550, y);
                    }

                    y += 32;
                }
            }
        }
    }

    public class AppConfig
    {
        public string SabaApiUrl { get; set; }
        public string SabaSocketUrl { get; set; }
        public string SabaToken { get; set; }
        public string SabaGid { get; set; }
        public string CmdTargetUrl { get; set; }
        public string CmdUsername { get; set; }
        public string CmdPassword { get; set; }
        public string CmdCookie { get; set; }
        public string UgTargetUrl { get; set; }
        public string UgUsername { get; set; }
        public string UgPassword { get; set; }
        public string UgCookie { get; set; }
    }
}
