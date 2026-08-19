using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SoiKeoApp.Models;

namespace SoiKeoApp.Crawlers
{
    public class SabaCrawler : IOddsCrawler
    {
        public string SourceName => "SABA";
        public string ApiUrl { get; set; } = "https://l0v1ib.bp7xvs95.com/(S(Tesqedix15f99c834bb9473f9a96d21ba6449e1a))/";
        public string AuthToken { get; set; } = "";
        public string CookieHeader { get; set; } = "";

        // Properties referenced by MainForm (kept active to avoid compile errors)
        public string SabaToken { get; set; } = "";
        public string SabaAccessToken { get; set; } = "";
        public string SabaRt { get; set; } = "";
        public string Token { get; set; } = "";
        public string Gid { get; set; } = "a8ff1be6d7bf4d9c";
        public string SocketUrl { get; set; } = "wss://3qvsm5.bp7xvs95.com";

        // Giao tiếp với WebView2 ẩn từ UI Thread
        public Microsoft.Web.WebView2.WinForms.WebView2? WebView { get; set; }

        public List<string> Logs { get; } = new List<string>();

        public void AddLog(string message)
        {
            Console.WriteLine($"[SABA CRAWLER] {message}");
            lock (Logs)
            {
                Logs.Add($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}");
                if (Logs.Count > 500)
                {
                    Logs.RemoveAt(0);
                }
            }
        }

        private string _loadedApiUrl = "";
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
                AddLog("[SABA] Bỏ qua quét tỷ lệ cược vì quy trình login/init đang chạy...");
                return matchOddsList;
            }

            try
            {
                if (WebView == null)
                {
                    AddLog("[SABA LỖI] WebView2 chưa được gán!");
                    return matchOddsList;
                }

                // Nếu URL cấu hình thay đổi hoặc chưa tải lần nào, ta mới điều hướng
                if (_loadedApiUrl != ApiUrl)
                {
                    AddLog($"[SABA] Khởi động trình duyệt ảo để tải Target URL: {ApiUrl}");
                    string homeHtml = await LoadUrlAndGetHtmlAsync(ApiUrl, 3000);
                    if (string.IsNullOrEmpty(homeHtml)) return matchOddsList;

                    var homeDoc = new HtmlAgilityPack.HtmlDocument();
                    homeDoc.LoadHtml(homeHtml);

                    var iframeNode = homeDoc.DocumentNode.SelectSingleNode("//iframe[@id='sportsFrame']");
                    if (iframeNode == null)
                    {
                        AddLog("[SABA] LỖI: Không tìm thấy thẻ iframe id='sportsFrame' trên trang chủ.");
                        return matchOddsList;
                    }

                    string iframeSrc = iframeNode.GetAttributeValue("src", "");
                    if (string.IsNullOrEmpty(iframeSrc)) return matchOddsList;

                    string iframeUrl = System.Net.WebUtility.HtmlDecode(iframeSrc);
                    if (!iframeUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        var baseUri = new Uri(ApiUrl);
                        iframeUrl = new Uri(baseUri, iframeUrl).ToString();
                    }

                    AddLog($"[SABA] Điều hướng WebView2 trực tiếp vào iframe: {iframeUrl}");
                    string initIframeHtml = await LoadUrlAndGetHtmlAsync(iframeUrl, 6000); // Đợi 6s cho lần đầu tiên để load các trận đấu
                    
                    _loadedApiUrl = ApiUrl; // Đánh dấu đã tải xong
                    AddLog("[SABA] Đã đồng bộ thành công với Web Socket của sảnh! Bắt đầu quét DOM động real-time...");
                }

                // Đọc HTML hiện tại từ DOM WebView2
                string iframeHtml = await ExecuteScriptOnWebViewAsync("document.documentElement.outerHTML");
                if (string.IsNullOrEmpty(iframeHtml))
                {
                    AddLog("[SABA] Cảnh báo: HTML lấy từ WebView2 rỗng.");
                    return matchOddsList;
                }

                // Log thông tin chẩn đoán
                string currentUrl = "";
                await SafeInvokeAsync(() => {
                    if (WebView != null && WebView.Source != null)
                    {
                        currentUrl = WebView.Source.ToString();
                    }
                });
                AddLog($"[SABA Debug] URL hiện tại: {currentUrl}");
                AddLog($"[SABA Debug] Chiều dài HTML: {iframeHtml.Length}. Đoạn đầu HTML: {(iframeHtml.Length > 250 ? iframeHtml.Substring(0, 250) : iframeHtml)}");

                var iframeDoc = new HtmlAgilityPack.HtmlDocument();
                iframeDoc.LoadHtml(iframeHtml);

                // Sử dụng XPath so khớp chính xác tên Class để tránh lấy các thẻ con như c-match-header, c-match__team...
                var matchNodes = iframeDoc.DocumentNode.SelectNodes("//*[contains(concat(' ', normalize-space(@class), ' '), ' c-match ') or contains(concat(' ', normalize-space(@class), ' '), ' match-row ')]");
                AddLog($"[SABA Debug] Tìm thấy: {(matchNodes != null ? matchNodes.Count.ToString() : "0")} thẻ c-match thực sự trong DOM.");

                if (matchNodes != null)
                {
                    int matchIdx = 0;
                    foreach (var matchNode in matchNodes)
                    {
                        matchIdx++;
                        string matchId = matchNode.GetAttributeValue("data-matchid", matchNode.GetAttributeValue("data-match-id", $"saba_{matchIdx}"));

                        // Trích xuất Tên Đội bóng (Home/Away) - Dùng class c-team-name chính xác
                        string homeTeam = "";
                        string awayTeam = "";

                        var teamNodes = matchNode.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-team-name ')]");
                        if (teamNodes != null && teamNodes.Count >= 2)
                        {
                            homeTeam = teamNodes[0].InnerText.Trim();
                            awayTeam = teamNodes[1].InnerText.Trim();
                        }

                        if (string.IsNullOrEmpty(homeTeam))
                        {
                            AddLog($"[SABA Debug] Bỏ qua trận index {matchIdx} vì không lấy được Tên Đội.");
                            continue;
                        }

                        // Trích xuất Số bàn thắng (Score)
                        string homeScore = "0";
                        string awayScore = "0";
                        var scoreNodes = matchNode.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-text-total ')]");
                        if (scoreNodes != null && scoreNodes.Count >= 2)
                        {
                            homeScore = scoreNodes[0].InnerText.Trim();
                            awayScore = scoreNodes[1].InnerText.Trim();
                        }

                        // Trích xuất Tên Giải Đấu
                        string league = "SABA Sports";
                        var leagueNode = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-league ')]");
                        if (leagueNode != null)
                        {
                            league = leagueNode.InnerText.Trim();
                        }

                        // Trích xuất Trạng thái trận đấu (LIVE hay Scheduled/Sắp diễn ra)
                        var timeNode = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-match-time__item ')]");
                        string matchTimeText = timeNode?.InnerText?.Trim() ?? "";
                        bool isLive = matchTimeText.IndexOf("TRỰC TIẾP", StringComparison.OrdinalIgnoreCase) >= 0;
                        string status = isLive ? "Live" : "Scheduled";
                        string matchTime = isLive ? "LIVE" : matchTimeText;

                        var oddsDetail = new OddsDetail
                        {
                            Source = "SABA",
                            UpdateTime = DateTime.Now
                        };

                        // 1. Cược chấp toàn trận: data-bt="1"
                        var hdpCol = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-bettype-col ') and @data-bt='1']");
                        if (hdpCol != null)
                        {
                            var lineNode = hdpCol.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-text-goal ')]");
                            oddsDetail.HandicapLine = lineNode?.InnerText.Trim() ?? "0";

                            var oddsNodes = hdpCol.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-odds ')]");
                            if (oddsNodes != null && oddsNodes.Count >= 2)
                            {
                                oddsDetail.HomeValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                                oddsDetail.AwayValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                                
                                if (matchIdx <= 5) // Log mẫu 5 trận đầu
                                {
                                    AddLog($"[SABA HDP] {homeTeam} - {awayTeam}: Line={oddsDetail.HandicapLine}, Home={oddsDetail.HomeValue}, Away={oddsDetail.AwayValue}");
                                }
                            }
                        }

                        // 2. Tài xỉu toàn trận: data-bt="3"
                        var ouCol = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-bettype-col ') and @data-bt='3']");
                        if (ouCol != null)
                        {
                            var lineNode = ouCol.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-text-goal ')]");
                            oddsDetail.OverUnderLine = lineNode?.InnerText.Trim() ?? "2.5";

                            var oddsNodes = ouCol.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-odds ')]");
                            if (oddsNodes != null && oddsNodes.Count >= 2)
                            {
                                oddsDetail.OverValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                                oddsDetail.UnderValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                                
                                if (matchIdx <= 5) // Log mẫu 5 trận đầu
                                {
                                    AddLog($"[SABA OU] {homeTeam} - {awayTeam}: Line={oddsDetail.OverUnderLine}, Over={oddsDetail.OverValue}, Under={oddsDetail.UnderValue}");
                                }
                            }
                        }

                        // 3. 1X2 toàn trận: data-bt="5"
                        var ft1x2Col = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-bettype-col ') and @data-bt='5']");
                        if (ft1x2Col != null)
                        {
                            var oddsNodes = ft1x2Col.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-odds ')]");
                            if (oddsNodes != null && oddsNodes.Count >= 3)
                            {
                                oddsDetail.Ft1X2Home = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                                oddsDetail.Ft1X2Away = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                                oddsDetail.Ft1X2Draw = ParseOddsValue(oddsNodes[2].InnerText.Trim());
                            }
                        }

                        // 4. Cược chấp hiệp 1: data-bt="7"
                        var fhHdpCol = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-bettype-col ') and @data-bt='7']");
                        if (fhHdpCol != null)
                        {
                            var lineNode = fhHdpCol.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-text-goal ')]");
                            oddsDetail.FhHandicapLine = lineNode?.InnerText.Trim() ?? "0";

                            var oddsNodes = fhHdpCol.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-odds ')]");
                            if (oddsNodes != null && oddsNodes.Count >= 2)
                            {
                                oddsDetail.FhHomeValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                                oddsDetail.FhAwayValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                            }
                        }

                        // 5. Tài xỉu hiệp 1: data-bt="8"
                        var fhOuCol = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-bettype-col ') and @data-bt='8']");
                        if (fhOuCol != null)
                        {
                            var lineNode = fhOuCol.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-text-goal ')]");
                            oddsDetail.FhOverUnderLine = lineNode?.InnerText.Trim() ?? "1.0";

                            var oddsNodes = fhOuCol.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-odds ')]");
                            if (oddsNodes != null && oddsNodes.Count >= 2)
                            {
                                oddsDetail.FhOverValue = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                                oddsDetail.FhUnderValue = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                            }
                        }

                        // 6. 1X2 hiệp 1: data-bt="15"
                        var fh1x2Col = matchNode.SelectSingleNode(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-bettype-col ') and @data-bt='15']");
                        if (fh1x2Col != null)
                        {
                            var oddsNodes = fh1x2Col.SelectNodes(".//*[contains(concat(' ', normalize-space(@class), ' '), ' c-odds ')]");
                            if (oddsNodes != null && oddsNodes.Count >= 3)
                            {
                                oddsDetail.Fh1X2Home = ParseOddsValue(oddsNodes[0].InnerText.Trim());
                                oddsDetail.Fh1X2Away = ParseOddsValue(oddsNodes[1].InnerText.Trim());
                                oddsDetail.Fh1X2Draw = ParseOddsValue(oddsNodes[2].InnerText.Trim());
                            }
                        }

                        var matchOdds = new MatchOdds
                        {
                            MatchId = matchId,
                            HomeTeam = homeTeam,
                            AwayTeam = awayTeam,
                            League = league,
                            Status = status,
                            MatchTime = matchTime
                        };
                        matchOdds.OddsBySource["SABA"] = oddsDetail;
                        matchOddsList.Add(matchOdds);
                    }
                }
            }
            catch (Exception ex)
            {
                AddLog($"[SABA LỖI] {ex.Message}");
            }

            return matchOddsList;
        }

        private decimal? ParseOddsValue(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            // Cho phép khớp cả số nguyên và số thập phân (e.g. 2, 1.31, -0.48)
            var match = System.Text.RegularExpressions.Regex.Match(text, @"-?\d+(\.\d+)?");
            if (match.Success && decimal.TryParse(match.Value, out decimal val))
            {
                return val;
            }
            return null;
        }

        private string? ParseLineValue(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var match = System.Text.RegularExpressions.Regex.Match(text, @"\d+(\.\d+)?(/\d+(\.\d+)?)?");
            if (match.Success)
            {
                return match.Value;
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
                    AddLog($"[SABA WebView] Đang khởi tạo WebView2...");
                    await WebView.EnsureCoreWebView2Async(null);

                    AddLog($"[SABA WebView] Đang điều hướng tới: {url}");
                    WebView.CoreWebView2.Navigate(url);

                    // Chờ tải xong trang
                    EventHandler<Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs>? completedHandler = null;
                    completedHandler = async (s, e) =>
                    {
                        WebView.CoreWebView2.NavigationCompleted -= completedHandler;
                        
                        if (!e.IsSuccess)
                        {
                            AddLog($"[SABA WebView] LỖI: Không thể tải trang. WebErrorStatus: {e.WebErrorStatus}");
                            tcs.TrySetResult("");
                            return;
                        }

                        AddLog($"[SABA WebView] Tải xong. Đang chờ {delayMs / 1000}s để JavaScript chạy...");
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

        public async Task LoginAsync()
        {
            if (_isLoggingIn) return;
            _isLoggingIn = true;
            AddLog($"[SABA] Bắt đầu đọc Target URL (bằng WebView2): {ApiUrl}");
            try
            {
                if (WebView == null)
                {
                    AddLog("[SABA LỖI] WebView2 chưa được gán từ MainForm!");
                    return;
                }

                // 1. Tải HTML động của Target URL và chờ 6s
                string homeHtml = await LoadUrlAndGetHtmlAsync(ApiUrl, 6000);
                if (string.IsNullOrEmpty(homeHtml))
                {
                    AddLog("[SABA] LỖI: Tải HTML trang chủ thất bại.");
                    return;
                }

                var homeDoc = new HtmlAgilityPack.HtmlDocument();
                homeDoc.LoadHtml(homeHtml);

                // 2. Tìm thẻ iframe id="sportsFrame"
                var iframeNode = homeDoc.DocumentNode.SelectSingleNode("//iframe[@id='sportsFrame']");
                if (iframeNode == null)
                {
                    AddLog("[SABA] LỖI: Không tìm thấy thẻ iframe id='sportsFrame' trên trang chủ.");
                    return;
                }

                string iframeSrc = iframeNode.GetAttributeValue("src", "");
                if (string.IsNullOrEmpty(iframeSrc))
                {
                    AddLog("[SABA] LỖI: Thẻ iframe không có thuộc tính src.");
                    return;
                }

                // Giải mã HTML entities nếu có (như &amp;)
                string iframeUrl = System.Net.WebUtility.HtmlDecode(iframeSrc);

                // Nếu URL của iframe là tương đối, hãy kết hợp với URL trang chủ
                if (!iframeUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    var baseUri = new Uri(ApiUrl);
                    iframeUrl = new Uri(baseUri, iframeUrl).ToString();
                }

                AddLog($"[SABA] Tìm thấy link iframe: {iframeUrl}");
                AddLog("[SABA] Đang tải nội dung iframe bằng WebView2...");

                // 3. Tải tiếp HTML động của Iframe và chờ 6s
                string iframeHtml = await LoadUrlAndGetHtmlAsync(iframeUrl, 6000);
                if (string.IsNullOrEmpty(iframeHtml))
                {
                    AddLog("[SABA] LỖI: Tải HTML iframe thất bại.");
                    return;
                }

                _loadedApiUrl = ApiUrl; // Đánh dấu đã tải xong sảnh iframe thành công
                AddLog("[SABA] Đã đồng bộ WebView2 với iframe sảnh SABA thành công.");
            }
            catch (Exception ex)
            {
                AddLog($"[SABA LỖI] {ex.Message}");
            }
            finally
            {
                _isLoggingIn = false;
            }
        }

        public async Task StartSocketAsync()
        {
            AddLog("[SABA] Bỏ qua quy trình kết nối Socket (Đã bị comment).");
            await Task.CompletedTask;
        }
    }
}
