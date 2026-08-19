using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SoiKeoApp.Models;

namespace SoiKeoApp.Crawlers
{
    public class CmdCrawler : IOddsCrawler
    {
        public string SourceName => "CMD";
        public string TargetUrl { get; set; } = "https://new88b8.vip/Lobby/Navigation?url=%2FAccount%2FLoginToSupplier%3FSupplierType%3DCmd";
        public string Username { get; set; } = "Admin1123";
        public string Password { get; set; } = "1234567890a";
        public string CookieHeader { get; set; } = "";

        // Giao tiếp với WebView2 ẩn từ UI Thread
        public Microsoft.Web.WebView2.WinForms.WebView2? WebView { get; set; }

        public List<string> Logs { get; } = new List<string>();

        public void AddLog(string message)
        {
            Console.WriteLine($"[CMD CRAWLER] {message}");
            lock (Logs)
            {
                Logs.Add($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}");
                if (Logs.Count > 500)
                {
                    Logs.RemoveAt(0);
                }
            }
        }

        private string _loadedTargetUrl = "";
        private bool _isLoggingIn = false;

        private async Task<string> ExecuteScriptOnWebViewAsync(string javascript)
        {
            if (WebView == null) return "";
            var tcs = new TaskCompletionSource<string>();
            await SafeInvokeAsync(async () =>
            {
                try
                {
                    string rawHtmlJson = await WebView.CoreWebView2.ExecuteScriptAsync(javascript);
                    string result = Newtonsoft.Json.JsonConvert.DeserializeObject<string>(rawHtmlJson) ?? rawHtmlJson;
                    tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            });
            return await tcs.Task;
        }

        public async Task<List<MatchOdds>> FetchOddsAsync(bool useMock = true)
        {
            if (useMock)
            {
                return await Task.FromResult(new List<MatchOdds>());
            }

            var matchOddsList = new List<MatchOdds>();

            if (_isLoggingIn)
            {
                AddLog("[CMD] Bỏ qua quét tỷ lệ cược vì quy trình login/init đang chạy...");
                return matchOddsList;
            }

            try
            {
                if (WebView == null)
                {
                    AddLog("[CMD LỖI] WebView2 chưa được gán!");
                    return matchOddsList;
                }

                // Nếu URL cấu hình thay đổi hoặc chưa tải lần nào, ta mới điều hướng
                if (_loadedTargetUrl != TargetUrl)
                {
                    AddLog($"[CMD] Khởi động trình duyệt ảo để tải Target URL: {TargetUrl}");
                    string homeHtml = await LoadUrlAndGetHtmlAsync(TargetUrl, 10000);
                    if (string.IsNullOrEmpty(homeHtml)) return matchOddsList;

                    var homeDoc = new HtmlAgilityPack.HtmlDocument();
                    homeDoc.LoadHtml(homeHtml);

                    var iframeNode = homeDoc.DocumentNode.SelectSingleNode("//iframe[@id='mainFrame' or @name='mainFrame' or contains(@id, 'mainFrame') or contains(@src, 'LoginToSupplier') or contains(@ng-src, 'Cmd')]");
                    if (iframeNode == null)
                    {
                        AddLog("[CMD] LỖI: Không tìm thấy thẻ iframe sảnh trên trang chủ.");
                        return matchOddsList;
                    }

                    string iframeSrc = iframeNode.GetAttributeValue("src", iframeNode.GetAttributeValue("ng-src", ""));
                    if (string.IsNullOrEmpty(iframeSrc))
                    {
                        AddLog("[CMD] LỖI: Thẻ iframe sảnh không có thuộc tính src.");
                        return matchOddsList;
                    }

                    string iframeUrl = System.Net.WebUtility.HtmlDecode(iframeSrc);
                    if (!iframeUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        var baseUri = new Uri(TargetUrl);
                        iframeUrl = new Uri(baseUri, iframeUrl).ToString();
                    }

                    AddLog($"[CMD] Điều hướng WebView2 trực tiếp vào iframe sảnh: {iframeUrl}");
                    string initIframeHtml = await LoadUrlAndGetHtmlAsync(iframeUrl, 10000); // Đợi 10s cho lần đầu tiên load các trận đấu
                    
                    _loadedTargetUrl = TargetUrl;
                    AddLog("[CMD] Đã đồng bộ thành công với iframe sảnh CMD! Bắt đầu quét DOM động real-time...");
                }

                // Đọc HTML hiện tại từ DOM WebView2
                string iframeHtml = await ExecuteScriptOnWebViewAsync("document.documentElement.outerHTML");
                if (string.IsNullOrEmpty(iframeHtml))
                {
                    AddLog("[CMD] Cảnh báo: HTML lấy từ WebView2 rỗng.");
                    return matchOddsList;
                }

                // Ghi log thông tin chẩn đoán
                string currentUrl = "";
                await SafeInvokeAsync(() => {
                    if (WebView != null && WebView.Source != null)
                    {
                        currentUrl = WebView.Source.ToString();
                    }
                });
                AddLog($"[CMD Debug] URL hiện tại: {currentUrl}");
                AddLog($"[CMD Debug] Chiều dài HTML: {iframeHtml.Length}. Đoạn đầu HTML: {(iframeHtml.Length > 300 ? iframeHtml.Substring(0, 300) : iframeHtml)}");

                var iframeDoc = new HtmlAgilityPack.HtmlDocument();
                iframeDoc.LoadHtml(iframeHtml);

                // Ghi log toàn bộ danh sách iframe con và đọc nội dung HTML bên trong
                var iframes = iframeDoc.DocumentNode.SelectNodes("//iframe");
                if (iframes != null)
                {
                    AddLog($"[CMD Debug] Tìm thấy {iframes.Count} iframe trong DOM:");
                    for (int i = 0; i < iframes.Count; i++)
                    {
                        var ifr = iframes[i];
                        string id = ifr.GetAttributeValue("id", "");
                        string name = ifr.GetAttributeValue("name", "");
                        string src = ifr.GetAttributeValue("src", "");
                        AddLog($"[CMD Debug Iframe {i + 1}] ID='{id}', Name='{name}', Src='{src}'");

                        // Chạy script lấy HTML bên trong iframe qua JavaScript
                        try
                        {
                            string jsGetIframeHtml = $@"
                            (function() {{
                                try {{
                                    let frames = document.querySelectorAll('iframe');
                                    if (frames.length > {i}) {{
                                        let doc = frames[{i}].contentDocument || (frames[{i}].contentWindow ? frames[{i}].contentWindow.document : null);
                                        if (doc) return doc.documentElement.outerHTML;
                                    }}
                                    return 'CORS_OR_NULL';
                                }} catch (e) {{
                                    return 'ERROR: ' + e.message;
                                }}
                            }})();";
                            string innerIframeHtml = await ExecuteScriptOnWebViewAsync(jsGetIframeHtml);
                            if (!string.IsNullOrEmpty(innerIframeHtml) && !innerIframeHtml.StartsWith("CORS") && !innerIframeHtml.StartsWith("ERROR"))
                            {
                                AddLog($"[CMD Debug Iframe {i + 1}] Đã lấy được HTML bên trong ({innerIframeHtml.Length} ký tự).");
                                System.IO.File.WriteAllText($"cmd_iframe_{i + 1}.html", innerIframeHtml);

                                // Kiểm tra xem iframe này có chứa tblData2 hay không
                                var subDoc = new HtmlAgilityPack.HtmlDocument();
                                subDoc.LoadHtml(innerIframeHtml);
                                var tbl = subDoc.DocumentNode.SelectSingleNode("//table[@id='tblData2']");
                                if (tbl != null)
                                {
                                    AddLog($"[CMD Debug Iframe {i + 1}] >>> ĐÃ TÌM THẤY table id='tblData2' BÊN TRONG IFRAME {i + 1}! <<<");
                                    iframeDoc = subDoc; // Chuyển nguồn parse sang iframe này
                                }
                            }
                            else
                            {
                                AddLog($"[CMD Debug Iframe {i + 1}] Kết quả truy cập nội dung: {innerIframeHtml}");
                            }
                        }
                        catch (Exception ex)
                        {
                            AddLog($"[CMD Debug Iframe {i + 1} Lỗi] {ex.Message}");
                        }
                    }
                }

                // Lưu tạm HTML snapshot của trang cha
                try
                {
                    System.IO.File.WriteAllText("cmd_last_dom.html", iframeHtml);
                }
                catch { }

                matchOddsList = ParseHtml(iframeDoc);
                AddLog($"[CMD] Đã quét được {matchOddsList.Count} trận đấu từ DOM.");
            }
            catch (Exception ex)
            {
                AddLog($"[CMD LỖI] {ex.Message}");
            }

            return matchOddsList;
        }

        private List<MatchOdds> ParseHtml(HtmlAgilityPack.HtmlDocument doc)
        {
            var list = new List<MatchOdds>();

            // 1. Tìm table có id="tblData2"
            var tableNode = doc.DocumentNode.SelectSingleNode("//table[@id='tblData2']");
            if (tableNode == null)
            {
                AddLog("[CMD Debug] Không tìm thấy bảng <table id='tblData2'> trong DOM.");
                // Tìm kiếm dự phòng trên toàn bộ Document nếu bảng không có id hoặc nằm ngoài
                tableNode = doc.DocumentNode;
            }
            else
            {
                AddLog("[CMD Debug] Đã tìm thấy <table id='tblData2'>.");
            }

            // 2. Tìm tất cả các thẻ tr có class chứa 'match' và có thuộc tính 'groupid'
            var rows = tableNode.SelectNodes(".//tr[contains(concat(' ', normalize-space(@class), ' '), ' match ') and @groupid]");
            if (rows == null || rows.Count == 0)
            {
                // Thử tìm tr có @groupid nếu class match có biến thể
                rows = tableNode.SelectNodes(".//tr[@groupid]");
            }

            if (rows == null || rows.Count == 0)
            {
                AddLog("[CMD Debug] Không tìm thấy dòng <tr groupid=...> nào trong table.");
                return list;
            }

            AddLog($"[CMD Debug] Tìm thấy tổng cộng {rows.Count} dòng <tr> có groupid.");

            // 3. Lọc lấy dòng <tr> đầu tiên của mỗi groupid
            var seenGroupIds = new HashSet<string>();
            var firstRowsOfGroup = new List<HtmlAgilityPack.HtmlNode>();

            foreach (var row in rows)
            {
                string groupId = row.GetAttributeValue("groupid", "").Trim();
                if (string.IsNullOrEmpty(groupId)) continue;

                if (!seenGroupIds.Contains(groupId))
                {
                    seenGroupIds.Add(groupId);
                    firstRowsOfGroup.Add(row);
                }
            }

            AddLog($"[CMD Debug] Lọc được {firstRowsOfGroup.Count} trận đấu duy nhất (theo groupid đầu tiên).");

            int matchIdx = 0;
            foreach (var row in firstRowsOfGroup)
            {
                matchIdx++;
                string rowId = row.GetAttributeValue("id", $"CMD_{matchIdx}");
                string groupId = row.GetAttributeValue("groupid", "");
                string leagueId = row.GetAttributeValue("leagueid", "");

                // 1. Lấy thông tin Tên đội bóng
                string homeTeam = row.SelectSingleNode(".//*[starts-with(@id, 'ht_')]")?.InnerText?.Trim() ?? "";
                string awayTeam = row.SelectSingleNode(".//*[starts-with(@id, 'at_')]")?.InnerText?.Trim() ?? "";

                if (string.IsNullOrEmpty(homeTeam))
                {
                    homeTeam = row.SelectSingleNode(".//*[contains(@class, 'home') or contains(@class, 'team-home')]")?.InnerText?.Trim() ?? "";
                    awayTeam = row.SelectSingleNode(".//*[contains(@class, 'away') or contains(@class, 'team-away')]")?.InnerText?.Trim() ?? "";
                }

                // 2. Lấy thông tin Giải đấu
                string league = row.GetAttributeValue("data-league", "");
                if (string.IsNullOrEmpty(league))
                {
                    var leagueNode = row.SelectSingleNode(".//*[contains(@class, 'league') or contains(@class, 'leaguename')]");
                    if (leagueNode != null)
                    {
                        league = leagueNode.InnerText.Trim();
                    }
                    else
                    {
                        league = string.IsNullOrEmpty(leagueId) ? "CMD Sports" : leagueId;
                    }
                }

                // 3. Lấy thông tin Thời gian & Trạng thái Live
                string topTime = row.SelectSingleNode(".//*[starts-with(@id, 'top_')]")?.InnerText?.Trim() ?? "";
                var liveNode = row.SelectSingleNode(".//span[contains(@class, 'live')]");
                string runAttr = row.GetAttributeValue("run", "0");
                bool isLive = runAttr == "1" || liveNode != null;

                string matchTime = isLive ? "LIVE" : (!string.IsNullOrEmpty(topTime) ? topTime : "Scheduled");
                string status = isLive ? "Live" : "Scheduled";

                var oddsDetail = new OddsDetail
                {
                    Source = SourceName,
                    GroupId = groupId,
                    UpdateTime = DateTime.Now
                };

                // 4. FT 1X2 (td.Dbox_b4: Home, Away, Draw)
                var ft1x2Col = row.SelectSingleNode(".//td[contains(@class, 'Dbox_b4') and not(contains(@class, 'bg-half'))]");
                if (ft1x2Col != null)
                {
                    var oddsNodes = ft1x2Col.SelectNodes(".//a[contains(@class, 'odds')]");
                    if (oddsNodes != null && oddsNodes.Count >= 3)
                    {
                        oddsDetail.Ft1X2Home = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                        oddsDetail.Ft1X2Away = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                        oddsDetail.Ft1X2Draw = ParseOddsValue(oddsNodes[2].InnerText.Trim());
                    }
                }

                // 5. FT Kèo Chấp (td.Dbox_b2)
                var ftHdpCol = row.SelectSingleNode(".//td[contains(@class, 'Dbox_b2')]");
                if (ftHdpCol != null)
                {
                    var lineNode = ftHdpCol.SelectSingleNode(".//b[starts-with(@id, 'rbd_')]");
                    string hdpLineText = lineNode?.InnerText ?? "0";
                    hdpLineText = System.Net.WebUtility.HtmlDecode(hdpLineText);
                    // Lọc lấy dòng có chứa số hoặc dấu /
                    var lines = hdpLineText.Split(new[] { '\r', '\n', '<', '>' }, StringSplitOptions.RemoveEmptyEntries)
                                           .Select(s => s.Trim())
                                           .Where(s => !string.IsNullOrEmpty(s) && s != "br")
                                           .ToList();
                    oddsDetail.HandicapLine = lines.Count > 0 ? lines[0] : "0";

                    var oddsNodes = ftHdpCol.SelectNodes(".//span[starts-with(@id, 'hdpd_')]//a[contains(@class, 'odds')]");
                    if (oddsNodes != null && oddsNodes.Count >= 2)
                    {
                        oddsDetail.HomeValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                        oddsDetail.AwayValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                    }
                }

                // 6. FT Tài Xỉu (td.Dbox_b3 không có bg-half)
                var ftOuCol = row.SelectSingleNode(".//td[contains(@class, 'Dbox_b3') and not(contains(@class, 'bg-half'))]");
                if (ftOuCol != null)
                {
                    var lineNode = ftOuCol.SelectSingleNode(".//b[starts-with(@id, 'rboud_')]");
                    string lineText = lineNode?.InnerText ?? "2.5";
                    lineText = System.Net.WebUtility.HtmlDecode(lineText);
                    var lines = lineText.Split(new[] { '\r', '\n', '<', '>' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(s => s.Trim())
                                        .Where(s => !string.IsNullOrEmpty(s) && s != "br")
                                        .ToList();
                    oddsDetail.OverUnderLine = lines.Count > 0 ? lines[0] : "2.5";

                    var oddsNodes = ftOuCol.SelectNodes(".//div[starts-with(@id, 'oud_')]//a[contains(@class, 'odds')]");
                    if (oddsNodes != null && oddsNodes.Count >= 2)
                    {
                        oddsDetail.OverValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                        oddsDetail.UnderValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                    }
                }

                // 7. FH 1X2 (td.Dbox_b4.bg-half)
                var fh1x2Col = row.SelectSingleNode(".//td[contains(@class, 'Dbox_b4') and contains(@class, 'bg-half')]");
                if (fh1x2Col != null)
                {
                    var oddsNodes = fh1x2Col.SelectNodes(".//a[contains(@class, 'odds')]");
                    if (oddsNodes != null && oddsNodes.Count >= 3)
                    {
                        oddsDetail.Fh1X2Home = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                        oddsDetail.Fh1X2Away = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                        oddsDetail.Fh1X2Draw = ParseOddsValue(oddsNodes[2].InnerText.Trim());
                    }
                }

                // 8. FH Kèo Chấp (td.Dbox_b5.bg-half)
                var fhHdpCol = row.SelectSingleNode(".//td[contains(@class, 'Dbox_b5') and contains(@class, 'bg-half')]");
                if (fhHdpCol != null)
                {
                    var lineNode = fhHdpCol.SelectSingleNode(".//b[starts-with(@id, 'rbd_')]");
                    string fhHdpText = lineNode?.InnerText ?? "0";
                    fhHdpText = System.Net.WebUtility.HtmlDecode(fhHdpText);
                    var lines = fhHdpText.Split(new[] { '\r', '\n', '<', '>' }, StringSplitOptions.RemoveEmptyEntries)
                                         .Select(s => s.Trim())
                                         .Where(s => !string.IsNullOrEmpty(s) && s != "br")
                                         .ToList();
                    oddsDetail.FhHandicapLine = lines.Count > 0 ? lines[0] : "0";

                    var oddsNodes = fhHdpCol.SelectNodes(".//span[starts-with(@id, 'hdpd_')]//a[contains(@class, 'odds')]");
                    if (oddsNodes != null && oddsNodes.Count >= 2)
                    {
                        oddsDetail.FhHomeValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                        oddsDetail.FhAwayValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                    }
                }

                // 9. FH Tài Xỉu (td.Dbox_b3.bg-half)
                var fhOuCol = row.SelectSingleNode(".//td[contains(@class, 'Dbox_b3') and contains(@class, 'bg-half')]");
                if (fhOuCol != null)
                {
                    var lineNode = fhOuCol.SelectSingleNode(".//b[starts-with(@id, 'rboud_')]");
                    string lineText = lineNode?.InnerText ?? "1.0";
                    lineText = System.Net.WebUtility.HtmlDecode(lineText);
                    var lines = lineText.Split(new[] { '\r', '\n', '<', '>' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(s => s.Trim())
                                        .Where(s => !string.IsNullOrEmpty(s) && s != "br")
                                        .ToList();
                    oddsDetail.FhOverUnderLine = lines.Count > 0 ? lines[0] : "1.0";

                    var oddsNodes = fhOuCol.SelectNodes(".//div[starts-with(@id, 'oud_')]//a[contains(@class, 'odds')]");
                    if (oddsNodes != null && oddsNodes.Count >= 2)
                    {
                        oddsDetail.FhOverValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                        oddsDetail.FhUnderValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                    }
                }

                var matchOdds = new MatchOdds
                {
                    MatchId = !string.IsNullOrEmpty(groupId) ? $"cmd_{groupId}" : rowId,
                    GroupId = groupId,
                    HomeTeam = !string.IsNullOrEmpty(homeTeam) ? homeTeam : $"Đội Nhà ({rowId})",
                    AwayTeam = !string.IsNullOrEmpty(awayTeam) ? awayTeam : $"Đội Khách ({rowId})",
                    League = league,
                    Status = status,
                    MatchTime = matchTime
                };

                matchOdds.OddsBySource[SourceName] = oddsDetail;
                list.Add(matchOdds);
            }

            return list;
        }

        private decimal? ParseOddsValue(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var match = System.Text.RegularExpressions.Regex.Match(text, @"-?\d+(\.\d+)?");
            if (match.Success && decimal.TryParse(match.Value, out decimal val))
            {
                return val;
            }
            return null;
        }

        private Task SafeInvokeAsync(Action action)
        {
            if (WebView != null && WebView.InvokeRequired)
            {
                var tcs = new TaskCompletionSource<bool>();
                WebView.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        action();
                        tcs.SetResult(true);
                    }
                    catch (Exception ex)
                    {
                        tcs.SetException(ex);
                    }
                }));
                return tcs.Task;
            }
            else
            {
                action();
                return Task.CompletedTask;
            }
        }

        public async Task<string> LoadUrlAndGetHtmlAsync(string url, int delayMs)
        {
            if (WebView == null) return "";

            var tcs = new TaskCompletionSource<string>();

            await SafeInvokeAsync(async () =>
            {
                try
                {
                    AddLog($"[CMD WebView] Đang khởi tạo WebView2...");
                    await WebView.EnsureCoreWebView2Async(null);

                    AddLog($"[CMD WebView] Đang điều hướng tới: {url}");
                    WebView.CoreWebView2.Navigate(url);

                    EventHandler<Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs>? completedHandler = null;
                    completedHandler = async (s, e) =>
                    {
                        WebView.CoreWebView2.NavigationCompleted -= completedHandler;
                        
                        if (!e.IsSuccess)
                        {
                            AddLog($"[CMD WebView] LỖI: Không thể tải trang. WebErrorStatus: {e.WebErrorStatus}");
                            tcs.TrySetResult("");
                            return;
                        }

                        AddLog($"[CMD WebView] Tải xong. Đang chờ {delayMs / 1000}s để JavaScript chạy...");
                        await Task.Delay(delayMs);

                        try
                        {
                            string rawHtmlJson = await WebView.CoreWebView2.ExecuteScriptAsync("document.documentElement.outerHTML");
                            string html = Newtonsoft.Json.JsonConvert.DeserializeObject<string>(rawHtmlJson) ?? rawHtmlJson;
                            tcs.TrySetResult(html);
                        }
                        catch (Exception ex)
                        {
                            tcs.TrySetException(ex);
                        }
                    };

                    WebView.CoreWebView2.NavigationCompleted += completedHandler;
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            });

            return await tcs.Task;
        }

        public async Task<bool> PerformLoginAutomationAsync()
        {
            try
            {
                AddLog($"[CMD] Đang tự động điền Username: {Username} và Password...");

                // JavaScript tìm các ô input và nút submit
                string jsLogin = $@"
                (function() {{
                    let userInputs = document.querySelectorAll('input[type=""text""], input[type=""email""], input[name*=""user"" i], input[id*=""user"" i], input[placeholder*=""tài khoản"" i], input[placeholder*=""user"" i], input[placeholder*=""đăng nhập"" i]');
                    let passInputs = document.querySelectorAll('input[type=""password""], input[name*=""pass"" i], input[id*=""pass"" i], input[placeholder*=""mật khẩu"" i], input[placeholder*=""pass"" i]');
                    
                    let userFilled = false;
                    let passFilled = false;

                    if (userInputs.length > 0) {{
                        let userInput = userInputs[0];
                        userInput.focus();
                        userInput.value = '{Username.Replace("'", "\\'")}';
                        userInput.dispatchEvent(new Event('input', {{ bubbles: true }}));
                        userInput.dispatchEvent(new Event('change', {{ bubbles: true }}));
                        userFilled = true;
                    }}

                    if (passInputs.length > 0) {{
                        let passInput = passInputs[0];
                        passInput.focus();
                        passInput.value = '{Password.Replace("'", "\\'")}';
                        passInput.dispatchEvent(new Event('input', {{ bubbles: true }}));
                        passInput.dispatchEvent(new Event('change', {{ bubbles: true }}));
                        passFilled = true;
                    }}

                    // Tìm nút Submit hoặc Button đăng nhập
                    let submitBtn = document.querySelector('button[type=""submit""], input[type=""submit""]');
                    if (!submitBtn) {{
                        let btns = document.querySelectorAll('button, a.btn, div.btn');
                        for (let b of btns) {{
                            let text = (b.innerText || b.textContent || '').toLowerCase();
                            if (text.includes('đăng nhập') || text.includes('login') || text.includes('sign in')) {{
                                submitBtn = b;
                                break;
                            }}
                        }}
                    }}

                    if (submitBtn) {{
                        setTimeout(() => {{
                            submitBtn.click();
                        }}, 500);
                        return 'OK_CLICKED';
                    }}

                    return 'FILLED_USER:' + userFilled + '_PASS:' + passFilled;
                }})();";

                string loginRes = await ExecuteScriptOnWebViewAsync(jsLogin);
                AddLog($"[CMD Login JS Result] {loginRes}");
                return true;
            }
            catch (Exception ex)
            {
                AddLog($"[CMD Login Error] {ex.Message}");
                return false;
            }
        }

        public async Task LoginAsync()
        {
            if (_isLoggingIn) return;
            _isLoggingIn = true;
            AddLog($"[CMD] Bắt đầu mở trang đăng nhập Target URL: {TargetUrl}");
            try
            {
                if (WebView == null)
                {
                    AddLog("[CMD LỖI] WebView2 chưa được gán từ MainForm!");
                    return;
                }

                // 1. Mở trang đăng nhập / Target URL
                string homeHtml = await LoadUrlAndGetHtmlAsync(TargetUrl, 4000);
                if (string.IsNullOrEmpty(homeHtml))
                {
                    AddLog("[CMD] LỖI: Tải HTML trang chủ thất bại.");
                    return;
                }

                // 2. Điền username/password và bấm nút submit
                await PerformLoginAutomationAsync();
                AddLog("[CMD] Đã bấm Đăng nhập. Chờ 10 giây để hệ thống xác thực, hoàn tất loading và chuyển trang...");
                await Task.Delay(10000);

                // 3. Đọc lại HTML trang sau khi đăng nhập thành công để tìm iframe
                string postLoginHtml = await ExecuteScriptOnWebViewAsync("document.documentElement.outerHTML");
                if (string.IsNullOrEmpty(postLoginHtml)) postLoginHtml = homeHtml;

                var postLoginDoc = new HtmlAgilityPack.HtmlDocument();
                postLoginDoc.LoadHtml(postLoginHtml);

                // Tìm iframe chứa nhà cung cấp hoặc id mainFrame
                var iframeNode = postLoginDoc.DocumentNode.SelectSingleNode("//iframe[@id='mainFrame' or @name='mainFrame' or contains(@id, 'mainFrame') or contains(@src, 'LoginToSupplier') or contains(@ng-src, 'Cmd')]");
                if (iframeNode != null)
                {
                    string iframeSrc = iframeNode.GetAttributeValue("src", iframeNode.GetAttributeValue("ng-src", ""));
                    if (!string.IsNullOrEmpty(iframeSrc))
                    {
                        string iframeUrl = System.Net.WebUtility.HtmlDecode(iframeSrc);
                        if (!iframeUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        {
                            var baseUri = new Uri(TargetUrl);
                            iframeUrl = new Uri(baseUri, iframeUrl).ToString();
                        }

                        AddLog($"[CMD] Tìm thấy link iframe sảnh sau đăng nhập: {iframeUrl}");
                        AddLog("[CMD] Đang tải nội dung iframe bằng WebView2 (chờ 10s để sảnh CMD load đầy đủ)...");

                        string iframeHtml = await LoadUrlAndGetHtmlAsync(iframeUrl, 10000);
                        if (!string.IsNullOrEmpty(iframeHtml))
                        {
                            _loadedTargetUrl = TargetUrl;
                            AddLog("[CMD] Đã đồng bộ WebView2 với iframe sảnh CMD thành công.");
                        }
                    }
                }
                else
                {
                    _loadedTargetUrl = TargetUrl;
                    AddLog("[CMD] Đã đăng nhập và hoàn tất tải trang sảnh CMD.");
                }
            }
            catch (Exception ex)
            {
                AddLog($"[CMD LỖI] {ex.Message}");
            }
            finally
            {
                _isLoggingIn = false;
            }
        }
    }
}

