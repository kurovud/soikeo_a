using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using HtmlAgilityPack;
using SoiKeoApp.Models;

namespace SoiKeoApp.Crawlers
{
    public class UgCrawler : BaseCrawler, IOddsCrawler
    {
        public string SourceName => "UG";
        public string TargetUrl { get; set; } = "https://new88b8.vip/Lobby/Navigation?url=%2FAccount%2FLoginToSupplier%3FSupplierType%3DUg";
        public string Username { get; set; } = "Baaba";
        public string Password { get; set; } = "123456a";

        // Giao tiếp với WebView2 ẩn từ UI Thread
        public Microsoft.Web.WebView2.WinForms.WebView2? WebView { get; set; }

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
                    AddLog($"[UG WebView] Đang khởi tạo WebView2...");
                    await WebView.EnsureCoreWebView2Async(null);

                    AddLog($"[UG WebView] Đang điều hướng tới: {url}");
                    WebView.CoreWebView2.Navigate(url);

                    EventHandler<Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs>? completedHandler = null;
                    completedHandler = async (s, e) =>
                    {
                        WebView.CoreWebView2.NavigationCompleted -= completedHandler;
                        
                        if (!e.IsSuccess)
                        {
                            AddLog($"[UG WebView] LỖI: Không thể tải trang. WebErrorStatus: {e.WebErrorStatus}");
                            tcs.TrySetResult("");
                            return;
                        }

                        AddLog($"[UG WebView] Tải xong. Đang chờ {delayMs / 1000}s để JavaScript chạy...");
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
                AddLog($"[UG] Đang tự động điền Username: {Username} và Password...");

                string jsLogin = $@"
                (function() {{
                    let userInputs = document.querySelectorAll('input[type=""text""], input[type=""email""], input[name*=""user"" i], input[id*=""user"" i], input[placeholder*=""tài khoản"" i], input[placeholder*=""user"" i], input[placeholder*=""đăng nhập"" i]');
                    let passInputs = document.querySelectorAll('input[type=""password""], input[name*=""pass"" i], input[id*=""pass"" i], input[placeholder*=""mật khẩu"" i], input[placeholder*=""pass"" i]');
                    
                    if (userInputs.length === 0 && passInputs.length === 0) {{
                        return 'ALREADY_IN_LOBBY_OR_LOGGED_IN';
                    }}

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
                AddLog($"[UG Login JS Result] {loginRes}");
                return true;
            }
            catch (Exception ex)
            {
                AddLog($"[UG Login Error] {ex.Message}");
                return false;
            }
        }

        public async Task LoginAsync()
        {
            if (_isLoggingIn) return;
            _isLoggingIn = true;
            AddLog($"[UG] Bắt đầu mở trang đăng nhập Target URL: {TargetUrl}");
            try
            {
                if (WebView == null)
                {
                    AddLog("[UG LỖI] WebView2 chưa được gán từ MainForm!");
                    return;
                }

                string homeHtml = await LoadUrlAndGetHtmlAsync(TargetUrl, 4000);
                if (string.IsNullOrEmpty(homeHtml))
                {
                    AddLog("[UG] LỖI: Tải HTML trang chủ thất bại.");
                    return;
                }

                await PerformLoginAutomationAsync();
                AddLog("[UG] Đã bấm Đăng nhập. Chờ 5 giây để hệ thống xác thực...");
                await Task.Delay(5000);

                string directSupplierUrl = "https://new88b8.vip/Account/LoginToSupplier?SupplierType=Ug";
                AddLog($"[UG] Điều hướng WebView2 trực tiếp vào sảnh UG: {directSupplierUrl}");
                await LoadUrlAndGetHtmlAsync(directSupplierUrl, 8000);
                _loadedTargetUrl = TargetUrl;
                AddLog("[UG] Đã hoàn tất đăng nhập và kết nối sảnh UG.");
            }
            catch (Exception ex)
            {
                AddLog($"[UG LỖI] {ex.Message}");
            }
            finally
            {
                _isLoggingIn = false;
            }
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
                AddLog("[UG] Bỏ qua quét tỷ lệ cược vì quy trình login/init đang chạy...");
                return matchOddsList;
            }

            try
            {
                if (WebView != null)
                {
                    string currentUrl = "";
                    await SafeInvokeAsync(() => {
                        if (WebView != null && WebView.Source != null)
                        {
                            currentUrl = WebView.Source.ToString();
                        }
                    });

                    if (_loadedTargetUrl != TargetUrl || currentUrl.Contains("Lobby/Navigation") || string.IsNullOrEmpty(currentUrl))
                    {
                        AddLog($"[UG] Điều hướng WebView2 trực tiếp vào sảnh UG: https://new88b8.vip/Account/LoginToSupplier?SupplierType=Ug");
                        string directSupplierUrl = "https://new88b8.vip/Account/LoginToSupplier?SupplierType=Ug";
                        await LoadUrlAndGetHtmlAsync(directSupplierUrl, 8000);
                        _loadedTargetUrl = TargetUrl;
                        AddLog("[UG] Đã đồng bộ thành công với sảnh UG! Bắt đầu quét DOM real-time...");
                    }

                    string html = await ExecuteScriptOnWebViewAsync("document.documentElement.outerHTML");
                    if (!string.IsNullOrEmpty(html))
                    {
                        await SafeInvokeAsync(() => {
                            if (WebView != null && WebView.Source != null)
                            {
                                currentUrl = WebView.Source.ToString();
                            }
                        });
                        AddLog($"[UG Debug] URL hiện tại: {currentUrl}");

                        // Chờ các phần tử trận đấu hoặc nút cược xuất hiện trong DOM (tối đa 4s)
                        int maxWait = 8;
                        while (maxWait > 0)
                        {
                            string checkReadyJs = @"
                            (function() {
                                let matchCount = document.querySelectorAll('.event-information, .ug-match-info, .home-team, .ug-home-team, .ug-odds-btn, .option-btn, [id*=""_""]').length;
                                return matchCount.toString();
                            })();";
                            string countStr = await ExecuteScriptOnWebViewAsync(checkReadyJs);
                            if (int.TryParse(countStr, out int elementCount) && elementCount > 0)
                            {
                                AddLog($"[UG] Sảnh đã tải xong {elementCount} phần tử trận đấu/kèo cược real-time!");
                                break;
                            }
                            await Task.Delay(500);
                            maxWait--;
                        }

                        // Thử cào trực tiếp từ JS DOM của WebView2
                        // Thử cào trực tiếp từ JS DOM của WebView2 theo cấu trúc chính xác của sảnh UG
                        string jsExtractMatches = @"
                        (function() {
                            try {
                                let results = [];
                                let processedEventIds = new Set();

                                function cleanTeamName(str) {
                                    if (!str) return '';
                                    let lines = str.split(/[\r\n]+/).map(s => s.trim()).filter(s => s.length > 0);
                                    let name = lines.length > 0 ? lines[0] : str.trim();
                                    name = name.replace(/\s+\d+$/, '').trim();
                                    return name;
                                }

                                function formatLine(lineStr, dataHdp) {
                                    let raw = lineStr || dataHdp || '';
                                    if (!raw) return null;
                                    let cleaned = raw.replace(/Đội Nhà|Đội Khách|Home|Away|Tài|Xỉu|Over|Under|O|U|\(|\)/gi, '').trim();
                                    cleaned = cleaned.replace(/^[+-]/, '').trim();

                                    let fracMatch = cleaned.match(/\d+(\.\d+)?\s*\/\s*\d+(\.\d+)?/);
                                    if (fracMatch) {
                                        return fracMatch[0].replace(/\s+/g, '');
                                    }

                                    let numMatch = cleaned.match(/\d+(\.\d+)?/);
                                    if (numMatch) {
                                        let val = parseFloat(numMatch[0]);
                                        if (!isNaN(val)) {
                                            if (val === 0.25) return ""0/0.5"";
                                            if (val === 0.75) return ""0.5/1"";
                                            if (val === 1.25) return ""1/1.5"";
                                            if (val === 1.75) return ""1.5/2"";
                                            if (val === 2.25) return ""2/2.5"";
                                            if (val === 2.75) return ""2.5/3"";
                                            return val.toString();
                                        }
                                    }
                                    return cleaned || '0';
                                }

                                function parseBtn(el) {
                                    if (!el) return { line: null, odds: null };
                                    let btn = el.classList.contains('option-btn') || el.classList.contains('ug-odds-btn') ? el : (el.querySelector('.option-btn, .ug-odds-btn') || el);
                                    
                                    let oddsEl = btn.querySelector('.odds, .odd, .price, .val') || btn;
                                    let optionEl = btn.querySelector('.option, .handicap, .line, .ratio');

                                    let oddsText = oddsEl && oddsEl !== btn ? (oddsEl.innerText || oddsEl.textContent || '').trim() : '';
                                    let lineText = optionEl ? (optionEl.innerText || optionEl.textContent || '').trim() : '';
                                    let dataHdp = btn.getAttribute('data-handicap') || btn.getAttribute('data-ratio') || btn.getAttribute('data-line') || btn.getAttribute('data-odds');

                                    if (!oddsText) {
                                        let fullText = (btn.innerText || btn.textContent || '').trim();
                                        let lines = fullText.split(/[\r\n]+/).map(s => s.trim()).filter(s => s.length > 0);
                                        if (lines.length >= 2) {
                                            lineText = lines[0];
                                            oddsText = lines[lines.length - 1];
                                        } else if (lines.length === 1) {
                                            oddsText = lines[0];
                                        }
                                    }

                                    let cleanedOdds = null;
                                    if (oddsText) {
                                        let m = oddsText.match(/[+-]?\d+(\.\d+)?/);
                                        if (m) cleanedOdds = m[0];
                                    }

                                    return {
                                        line: formatLine(lineText, dataHdp),
                                        odds: cleanedOdds
                                    };
                                }

                                function getMarket(colEl) {
                                    if (!colEl || colEl.querySelector('.lock')) {
                                        return { line: null, v1: null, v2: null, v3: null };
                                    }

                                    let b1 = colEl.querySelector('.option-button[style*=""10000""]') 
                                          || colEl.querySelector('[id$=""_101001""], [id$=""_102001""], [id$=""_103001""], [id$=""_101011""], [id$=""_102011""], [id$=""_103011""]')
                                          || colEl.querySelector('.option-button:nth-child(1)');

                                    let b2 = colEl.querySelector('.option-button[style*=""10001""]') 
                                          || colEl.querySelector('[id$=""_101002""], [id$=""_102002""], [id$=""_103002""], [id$=""_101012""], [id$=""_102012""], [id$=""_103012""]')
                                          || colEl.querySelector('.option-button:nth-child(2)');

                                    let b3 = colEl.querySelector('[id$=""_103003""], [id$=""_103013""]')
                                          || colEl.querySelector('.option-button:nth-child(3)');

                                    let p1 = parseBtn(b1);
                                    let p2 = parseBtn(b2);
                                    let p3 = parseBtn(b3);

                                    let line = p1.line || p2.line || null;
                                    return { line: line, v1: p1.odds, v2: p2.odds, v3: p3.odds };
                                }

                                function parseMatch(box, fallbackEventId) {
                                    if (!box && !fallbackEventId) return null;
                                    let eventId = (box ? (box.id || box.getAttribute('data-eventid') || box.getAttribute('data-matchid') || box.getAttribute('data-id')) : null) || fallbackEventId;
                                    if (!eventId || processedEventIds.has(eventId)) return null;

                                    let cleanEventId = (eventId || '').replace(/^[^0-9]+/, '');

                                    let rootRow = (box ? (box.closest('.ug-match, .event, .ug-event-box, .event-box, .match-item, .event-page-event') || box.parentElement || box) : null);

                                    let homeTeam = '';
                                    let awayTeam = '';
                                    let league = 'UG Sports';
                                    let matchTime = 'Scheduled';

                                    if (rootRow) {
                                        let homeP = rootRow.querySelector('p[data-hometeamid], .ug-home-team p, .home-team p, .ug-home p, .ug-home-team, .home-team, .team-home, .ug-home');
                                        let awayP = rootRow.querySelector('p[data-awayteamid], .ug-away-team p, .away-team p, .ug-away p, .ug-away-team, .away-team, .team-away, .ug-away');

                                        if (homeP) homeTeam = cleanTeamName(homeP.innerText || homeP.textContent || '');
                                        if (awayP) awayTeam = cleanTeamName(awayP.innerText || awayP.textContent || '');

                                        if (!homeTeam || !awayTeam) {
                                            let pEls = rootRow.querySelectorAll('.event-team p, .event-information p, .team p, p[data-hometeamid], p[data-awayteamid], .event-page-title p');
                                            if (pEls && pEls.length >= 2) {
                                                homeTeam = cleanTeamName(pEls[0].innerText || pEls[0].textContent || '');
                                                awayTeam = cleanTeamName(pEls[1].innerText || pEls[1].textContent || '');
                                            }
                                        }

                                        let leagueEl = rootRow.querySelector('.tournament-name, .league-name, .tournament, .league, .ug-league')
                                                    || rootRow.closest('.tournament-box, .league-box, .ug-tournament-box')?.querySelector('.tournament-name, .league-name, .tournament, .league, .ug-league');
                                        if (leagueEl) league = cleanTeamName(leagueEl.innerText || leagueEl.textContent || '');

                                        let timeEl = rootRow.querySelector('.event-time, .ug-time, .time, .live-time');
                                        if (timeEl) matchTime = (timeEl.innerText || timeEl.textContent || '').trim();
                                    }

                                    if (!homeTeam || !awayTeam) {
                                        let infoEl = document.getElementById(eventId) || (cleanEventId ? document.getElementById(cleanEventId) : null);
                                        if (infoEl) {
                                            let hp = infoEl.querySelector('p[data-hometeamid], .ug-home-team p, .home-team p, .ug-home-team, .home-team');
                                            let ap = infoEl.querySelector('p[data-awayteamid], .ug-away-team p, .away-team p, .ug-away-team, .away-team');
                                            if (hp) homeTeam = cleanTeamName(hp.innerText || hp.textContent || '');
                                            if (ap) awayTeam = cleanTeamName(ap.innerText || ap.textContent || '');
                                        }
                                    }

                                    if (!homeTeam || !awayTeam) return null;

                                    // Lấy container chứa các cột kèo cược theo ID chuẩn của sảnh UG
                                    let oddsBox = document.getElementById('classicOddsBox_' + cleanEventId) 
                                               || document.getElementById('classicOddsBox_' + eventId)
                                               || (rootRow ? rootRow.querySelector('.ug-event-content-group, .event-content-group') : null);

                                    // Bóc tách 6 cột kèo
                                    let col1 = document.getElementById(cleanEventId + '_odds_1') || (oddsBox ? oddsBox.querySelector('.event-handicap:nth-child(1)') : null);
                                    let col2 = document.getElementById(cleanEventId + '_odds_2') || (oddsBox ? oddsBox.querySelector('.event-handicap:nth-child(2)') : null);
                                    let col3 = document.getElementById(cleanEventId + '_odds_3') || (oddsBox ? oddsBox.querySelector('.event-handicap:nth-child(3)') : null);
                                    let col4 = document.getElementById(cleanEventId + '_odds_4') || (oddsBox ? oddsBox.querySelector('.event-handicap:nth-child(4)') : null);
                                    let col5 = document.getElementById(cleanEventId + '_odds_5') || (oddsBox ? oddsBox.querySelector('.event-handicap:nth-child(5)') : null);
                                    let col6 = document.getElementById(cleanEventId + '_odds_6') || (oddsBox ? oddsBox.querySelector('.event-handicap:nth-child(6)') : null);

                                    let m1 = getMarket(col1);
                                    let m2 = getMarket(col2);
                                    let m3 = getMarket(col3);
                                    let m4 = getMarket(col4);
                                    let m5 = getMarket(col5);
                                    let m6 = getMarket(col6);

                                    processedEventIds.add(eventId);

                                    return {
                                        eventId: eventId,
                                        homeTeam: homeTeam,
                                        awayTeam: awayTeam,
                                        league: league,
                                        matchTime: matchTime,
                                        ftHdpLine: m1.line || '0',
                                        ftHomeOdds: m1.v1,
                                        ftAwayOdds: m1.v2,
                                        ftOuLine: m2.line || '2.5',
                                        ftOverOdds: m2.v1,
                                        ftUnderOdds: m2.v2,
                                        ft1x2Home: m3.v1,
                                        ft1x2Draw: m3.v2,
                                        ft1x2Away: m3.v3,
                                        fhHdpLine: m4.line || '0',
                                        fhHomeOdds: m4.v1,
                                        fhAwayOdds: m4.v2,
                                        fhOuLine: m5.line || '1.0',
                                        fhOverOdds: m5.v1,
                                        fhUnderOdds: m5.v2,
                                        fh1x2Home: m6.v1,
                                        fh1x2Draw: m6.v2,
                                        fh1x2Away: m6.v3
                                    };
                                }

                                // 1. Duyệt tất cả các match-info container
                                let matchElements = document.querySelectorAll('.event-information[id], .ug-match-info[id], [class*=""ug-match""][id], .event[id], .event-box[id], .match-item[id], tr.ug-match');
                                matchElements.forEach(box => {
                                    let id = box.id || box.getAttribute('data-id');
                                    let res = parseMatch(box, id);
                                    if (res) results.push(res);
                                });

                                // 2. Nếu chưa tìm thấy, gom theo các classicOddsBox
                                if (results.length === 0) {
                                    let oddsBoxes = document.querySelectorAll('[id*=""classicOddsBox_""]');
                                    oddsBoxes.forEach(box => {
                                        let id = box.id || '';
                                        let eventId = id.replace('classicOddsBox_', '');
                                        let res = parseMatch(box, eventId);
                                        if (res) results.push(res);
                                    });
                                }

                                return JSON.stringify(results);
                            } catch(e) {
                                return 'ERROR: ' + e.message;
                            }
                        })();";

                        string jsonRes = await ExecuteScriptOnWebViewAsync(jsExtractMatches);
                        if (!string.IsNullOrEmpty(jsonRes) && jsonRes.StartsWith("["))
                        {
                            var dtos = Newtonsoft.Json.JsonConvert.DeserializeObject<List<UgMatchDto>>(jsonRes);
                            if (dtos != null && dtos.Count > 0)
                            {
                                foreach (var dto in dtos)
                                {
                                    var m = new MatchOdds
                                    {
                                        MatchId = $"UG_{dto.eventId}",
                                        HomeTeam = dto.homeTeam,
                                        AwayTeam = dto.awayTeam,
                                        League = dto.league,
                                        Status = dto.matchTime != null && dto.matchTime.IndexOf("Live", StringComparison.OrdinalIgnoreCase) >= 0 ? "Live" : "Scheduled",
                                        MatchTime = dto.matchTime ?? "Scheduled"
                                    };

                                    var odds = new OddsDetail
                                    {
                                        Source = SourceName,
                                        UpdateTime = DateTime.Now,
                                        HandicapLine = dto.ftHdpLine ?? "0",
                                        HomeValue = ParseDecimalOdds(dto.ftHomeOdds),
                                        AwayValue = ParseDecimalOdds(dto.ftAwayOdds),

                                        OverUnderLine = dto.ftOuLine ?? "2.5",
                                        OverValue = ParseDecimalOdds(dto.ftOverOdds),
                                        UnderValue = ParseDecimalOdds(dto.ftUnderOdds),

                                        Ft1X2Home = ParseDecimal1X2(dto.ft1x2Home),
                                        Ft1X2Away = ParseDecimal1X2(dto.ft1x2Away),
                                        Ft1X2Draw = ParseDecimal1X2(dto.ft1x2Draw),

                                        FhHandicapLine = dto.fhHdpLine ?? "0",
                                        FhHomeValue = ParseDecimalOdds(dto.fhHomeOdds),
                                        FhAwayValue = ParseDecimalOdds(dto.fhAwayOdds),

                                        FhOverUnderLine = dto.fhOuLine ?? "1.0",
                                        FhOverValue = ParseDecimalOdds(dto.fhOverOdds),
                                        FhUnderValue = ParseDecimalOdds(dto.fhUnderOdds),

                                        Fh1X2Home = ParseDecimal1X2(dto.fh1x2Home),
                                        Fh1X2Away = ParseDecimal1X2(dto.fh1x2Away),
                                        Fh1X2Draw = ParseDecimal1X2(dto.fh1x2Draw)
                                    };

                                    m.OddsBySource[SourceName] = odds;
                                    matchOddsList.Add(m);
                                }

                                if (dtos.Count > 0)
                                {
                                    var first = dtos[0];
                                    AddLog($"[UG Live DOM] {first.homeTeam} vs {first.awayTeam} -> HDP=[{first.ftHdpLine}] {first.ftHomeOdds}/{first.ftAwayOdds} | OU=[{first.ftOuLine}] {first.ftOverOdds}/{first.ftUnderOdds}");
                                }

                                AddLog($"[UG] CÀO THÀNH CÔNG {matchOddsList.Count} TRẬN ĐẤU (DỮ LIỆU CHUẨN XÁC TỪ WEBVIEW2 DOM)");
                                return matchOddsList;
                            }
                        }
                        else if (!string.IsNullOrEmpty(jsonRes) && jsonRes.StartsWith("ERROR"))
                        {
                            AddLog($"[UG JS Log Error] {jsonRes}");
                        }

                        // Nếu DOM chính không tìm thấy, quét tiếp trong các iframe
                        var doc = new HtmlAgilityPack.HtmlDocument();
                        doc.LoadHtml(html);

                        var iframes = doc.DocumentNode.SelectNodes("//iframe");
                        if (iframes != null)
                        {
                            for (int i = 0; i < iframes.Count; i++)
                            {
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
                                    string innerHtml = await ExecuteScriptOnWebViewAsync(jsGetIframeHtml);
                                    if (!string.IsNullOrEmpty(innerHtml) && !innerHtml.StartsWith("CORS") && !innerHtml.StartsWith("ERROR"))
                                    {
                                        var innerDoc = new HtmlAgilityPack.HtmlDocument();
                                        innerDoc.LoadHtml(innerHtml);
                                        var subMatches = ParseHtml(innerDoc);
                                        if (subMatches.Count > 0)
                                        {
                                            AddLog($"[UG] Đã tìm thấy {subMatches.Count} trận đấu bên trong iframe {i + 1}.");
                                            return subMatches;
                                        }
                                    }
                                }
                                catch { }
                            }
                        }

                        matchOddsList = ParseHtml(doc);
                        AddLog($"[UG] Đã quét được {matchOddsList.Count} trận đấu từ DOM.");
                        return matchOddsList;
                    }
                }

                // Fallback HTTP Request nếu WebView2 chưa được gắn
                AddLog($"[Request] Gửi GET request đến: {TargetUrl}");
                using (var client = CreateHttpClient())
                {
                    var html = await client.GetStringAsync(TargetUrl);
                    AddLog($"[Response] Nhận được HTML ({html.Length} ký tự).");
                    var doc = new HtmlAgilityPack.HtmlDocument();
                    doc.LoadHtml(html);
                    matchOddsList = ParseHtml(doc);
                    AddLog($"[Parse] Parse thành công {matchOddsList.Count} trận đấu.");
                    return matchOddsList;
                }
            }
            catch (Exception ex)
            {
                AddLog($"[LỖI] {ex.Message}");
                return matchOddsList;
            }
        }

        private List<MatchOdds> ParseHtml(HtmlAgilityPack.HtmlDocument doc)
        {
            var list = new List<MatchOdds>();

            // 1. Kiểm tra cấu trúc bảng chuẩn theo UgNote.md (.ug-match hoặc table.ug-table)
            var noteMatchRows = doc.DocumentNode.SelectNodes("//tr[contains(@class, 'ug-match')] | //div[contains(@class, 'ug-match')]");
            if (noteMatchRows != null && noteMatchRows.Count > 0)
            {
                int rowIdx = 0;
                foreach (var row in noteMatchRows)
                {
                    rowIdx++;
                    try
                    {
                        string league = row.GetAttributeValue("data-league", "")?.Trim() ?? "";
                        if (string.IsNullOrEmpty(league))
                        {
                            league = row.SelectSingleNode(".//*[contains(@class, 'ug-league')]")?.InnerText?.Trim() ?? "UG Sports";
                        }

                        string homeTeam = row.SelectSingleNode(".//*[contains(@class, 'ug-home')]")?.InnerText?.Trim() ?? "";
                        string awayTeam = row.SelectSingleNode(".//*[contains(@class, 'ug-away')]")?.InnerText?.Trim() ?? "";
                        string timeText = row.SelectSingleNode(".//*[contains(@class, 'ug-time')]")?.InnerText?.Trim() ?? "Scheduled";
                        bool isLive = row.SelectSingleNode(".//*[contains(@class, 'ug-live')]") != null || timeText.IndexOf("Live", StringComparison.OrdinalIgnoreCase) >= 0;

                        if (string.IsNullOrEmpty(homeTeam) || string.IsNullOrEmpty(awayTeam)) continue;

                        var match = new MatchOdds
                        {
                            MatchId = $"UG_row_{rowIdx}",
                            HomeTeam = homeTeam,
                            AwayTeam = awayTeam,
                            League = league,
                            Status = isLive ? "Live" : "Scheduled",
                            MatchTime = isLive ? "LIVE" : timeText
                        };

                        var odds = new OddsDetail
                        {
                            Source = SourceName,
                            UpdateTime = DateTime.Now,

                            HandicapLine = row.SelectSingleNode(".//*[contains(@class, 'ug-hdp-line')]")?.InnerText?.Trim() ?? "0",
                            HomeValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-hdp-home')]")?.InnerText?.Trim() ?? ""),
                            AwayValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-hdp-away')]")?.InnerText?.Trim() ?? ""),

                            OverUnderLine = row.SelectSingleNode(".//*[contains(@class, 'ug-ou-line')]")?.InnerText?.Trim() ?? "2.5",
                            OverValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-ou-over')]")?.InnerText?.Trim() ?? ""),
                            UnderValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-ou-under')]")?.InnerText?.Trim() ?? ""),

                            Ft1X2Home = ParseDecimal1X2(row.SelectSingleNode(".//*[contains(@class, 'ug-1x2-home')]")?.InnerText?.Trim() ?? ""),
                            Ft1X2Draw = ParseDecimal1X2(row.SelectSingleNode(".//*[contains(@class, 'ug-1x2-draw')]")?.InnerText?.Trim() ?? ""),
                            Ft1X2Away = ParseDecimal1X2(row.SelectSingleNode(".//*[contains(@class, 'ug-1x2-away')]")?.InnerText?.Trim() ?? ""),

                            FhHandicapLine = row.SelectSingleNode(".//*[contains(@class, 'ug-fh-hdp-line')]")?.InnerText?.Trim() ?? "0",
                            FhHomeValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-hdp-home')]")?.InnerText?.Trim() ?? ""),
                            FhAwayValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-hdp-away')]")?.InnerText?.Trim() ?? ""),

                            FhOverUnderLine = row.SelectSingleNode(".//*[contains(@class, 'ug-fh-ou-line')]")?.InnerText?.Trim() ?? "1.0",
                            FhOverValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-ou-over')]")?.InnerText?.Trim() ?? ""),
                            FhUnderValue = ParseDecimalOdds(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-ou-under')]")?.InnerText?.Trim() ?? ""),

                            Fh1X2Home = ParseDecimal1X2(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-1x2-home')]")?.InnerText?.Trim() ?? ""),
                            Fh1X2Draw = ParseDecimal1X2(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-1x2-draw')]")?.InnerText?.Trim() ?? ""),
                            Fh1X2Away = ParseDecimal1X2(row.SelectSingleNode(".//*[contains(@class, 'ug-fh-1x2-away')]")?.InnerText?.Trim() ?? "")
                        };

                        match.OddsBySource[SourceName] = odds;
                        list.Add(match);
                    }
                    catch { }
                }

                if (list.Count > 0) return list;
            }

            // 2. Lấy tất cả các nút kèo .ug-odds-btn hoặc .option-btn có thuộc tính ID
            var oddsBtns = doc.DocumentNode.SelectNodes("//div[contains(@class, 'ug-odds-btn') or contains(@class, 'option-btn')][@id]");
            
            if (oddsBtns != null && oddsBtns.Count > 0)
            {
                // Nhóm các nút kèo theo EventId (chuỗi nằm trước dấu _ cuối cùng trong thuộc tính ID)
                var eventGroups = oddsBtns
                    .Select(btn =>
                    {
                        string id = btn.GetAttributeValue("id", "");
                        int lastUnderscore = id.LastIndexOf('_');
                        if (lastUnderscore <= 0) return null;
                        string eventId = id.Substring(0, lastUnderscore);
                        string outcomeSuffix = id.Substring(lastUnderscore + 1);
                        return new { Btn = btn, EventId = eventId, OutcomeSuffix = outcomeSuffix };
                    })
                    .Where(x => x != null && !string.IsNullOrEmpty(x.EventId))
                    .GroupBy(x => x!.EventId)
                    .ToList();

                int matchIdx = 0;
                foreach (var group in eventGroups)
                {
                    matchIdx++;
                    try
                    {
                        string eventId = group.Key;
                        
                        // Tìm container chứa thông tin trận đấu dựa vào eventId hoặc ancestor của button
                        var firstBtn = group.First().Btn;
                        var container = doc.DocumentNode.SelectSingleNode($"//*[@id='classicOddsBox_{eventId}' or contains(@id, '{eventId}')]")
                                     ?? firstBtn.SelectSingleNode("./ancestor::div[contains(@class, 'event') or contains(@class, 'match') or contains(@class, 'box') or contains(@class, 'group')][last()]")
                                     ?? firstBtn.SelectSingleNode("./ancestor::div[contains(@class, 'event-content-group') or contains(@class, 'ug-event-content-group')][1]");

                        var infoNode = doc.DocumentNode.SelectSingleNode($"//*[@id='{eventId}']") ?? container;

                        string league = "UG Sports";
                        string matchTime = "Scheduled";
                        string homeTeam = "";
                        string awayTeam = "";

                        if (infoNode != null)
                        {
                            league = infoNode.SelectSingleNode(".//*[contains(@class, 'tournament') or contains(@class, 'league') or contains(@class, 'event-league') or contains(@class, 'ug-league')]")?.InnerText?.Trim()
                                  ?? infoNode.SelectSingleNode("./ancestor::*[contains(@class, 'tournament') or contains(@class, 'league')][1]")?.InnerText?.Trim()
                                  ?? "UG Sports";

                            matchTime = infoNode.SelectSingleNode(".//*[contains(@class, 'event-time') or contains(@class, 'time') or contains(@class, 'live-time') or contains(@class, 'ug-time')]")?.InnerText?.Trim() ?? "Scheduled";

                            homeTeam = infoNode.SelectSingleNode(".//*[contains(@class, 'home-team') or contains(@class, 'team-home') or contains(@class, 'home-name') or contains(@class, 'ug-home') or contains(@class, 'home')]//p")?.InnerText?.Trim()
                                    ?? infoNode.SelectSingleNode(".//*[contains(@class, 'home-team') or contains(@class, 'team-home') or contains(@class, 'home-name') or contains(@class, 'ug-home') or contains(@class, 'home')]")?.InnerText?.Trim() ?? "";

                            awayTeam = infoNode.SelectSingleNode(".//*[contains(@class, 'away-team') or contains(@class, 'team-away') or contains(@class, 'away-name') or contains(@class, 'ug-away') or contains(@class, 'away')]//p")?.InnerText?.Trim()
                                    ?? infoNode.SelectSingleNode(".//*[contains(@class, 'away-team') or contains(@class, 'team-away') or contains(@class, 'away-name') or contains(@class, 'ug-away') or contains(@class, 'away')]")?.InnerText?.Trim() ?? "";

                            if (string.IsNullOrEmpty(homeTeam) || string.IsNullOrEmpty(awayTeam))
                            {
                                var pEls = infoNode.SelectNodes(".//*[contains(@class, 'event-information') or contains(@class, 'event-team') or contains(@class, 'team')]//p");
                                if (pEls != null && pEls.Count >= 2)
                                {
                                    homeTeam = pEls[0].InnerText.Trim();
                                    awayTeam = pEls[1].InnerText.Trim();
                                }
                            }
                        }

                        homeTeam = CleanHtmlText(homeTeam);
                        awayTeam = CleanHtmlText(awayTeam);
                        league = CleanHtmlText(league);

                        if (string.IsNullOrEmpty(homeTeam) || string.IsNullOrEmpty(awayTeam))
                        {
                            continue;
                        }

                        // Helper đọc (Line, Odds) từ nhóm button của eventId với danh sách hậu tố ưu tiên
                        (string? line, string? odds) GetOddsInfo(params string[] suffixes)
                        {
                            var item = group.FirstOrDefault(g => suffixes.Contains(g!.OutcomeSuffix));
                            if (item == null) return (null, null);

                            var btnNode = item.Btn;

                            // Tìm node con chứa giá trị odds
                            var oddsNode = btnNode.SelectSingleNode(".//*[contains(@data-oddsexpression, 'decimal') or (contains(@class, 'odds') and not(contains(@class, 'ug-odds-btn')))]")
                                        ?? btnNode.SelectSingleNode("./div[contains(@class, 'odds')]")
                                        ?? btnNode.SelectSingleNode("./div[last()]");
                            
                            string? oddsStr = oddsNode?.InnerText?.Trim();

                            // Tìm node con chứa option line (ví dụ 0/0.5 hoặc 2.5)
                            var optionNode = btnNode.SelectSingleNode(".//*[contains(@class, 'option') and not(contains(@class, 'option-btn'))]")
                                         ?? btnNode.SelectSingleNode("./div[contains(@class, 'option')]");
                            
                            string? lineStr = optionNode?.InnerText?.Trim();
                            string? dataHandicap = btnNode.GetAttributeValue("data-handicap", null) 
                                                ?? btnNode.GetAttributeValue("data-ratio", null)
                                                ?? btnNode.GetAttributeValue("data-line", null)
                                                ?? btnNode.GetAttributeValue("data-odds", null);

                            if (!string.IsNullOrEmpty(oddsStr) && oddsStr.Contains("\n"))
                            {
                                var parts = oddsStr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                                                   .Select(p => p.Trim())
                                                   .Where(p => !string.IsNullOrEmpty(p))
                                                   .ToList();
                                if (parts.Count >= 2)
                                {
                                    if (string.IsNullOrEmpty(lineStr) || lineStr == "-") lineStr = parts[0];
                                    oddsStr = parts[parts.Count - 1];
                                }
                            }

                            if (string.IsNullOrEmpty(lineStr) || lineStr == "-")
                            {
                                if (!string.IsNullOrEmpty(dataHandicap))
                                {
                                    string dh = dataHandicap.Replace("-", "").Trim();
                                    if (decimal.TryParse(dh, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal val))
                                    {
                                        if (val == 0.25m) lineStr = "0/0.5";
                                        else if (val == 0.75m) lineStr = "0.5/1";
                                        else if (val == 1.25m) lineStr = "1/1.5";
                                        else if (val == 1.75m) lineStr = "1.5/2";
                                        else if (val == 2.25m) lineStr = "2/2.5";
                                        else if (val == 2.75m) lineStr = "2.5/3";
                                        else lineStr = val.ToString(System.Globalization.CultureInfo.InvariantCulture);
                                    }
                                    else
                                    {
                                        lineStr = dataHandicap;
                                    }
                                }
                            }

                            return (lineStr, oddsStr);
                        }

                        // --- FT Handicap (_101001: Home, _101002: Away) ---
                        var (hdpHomeLine, homeOddsStr) = GetOddsInfo("101001", "10101", "1011", "101");
                        var (hdpAwayLine, awayOddsStr) = GetOddsInfo("101002", "10102", "1012", "102");
                        string? hdpLine = !string.IsNullOrEmpty(hdpHomeLine) && hdpHomeLine != "-" ? hdpHomeLine : (!string.IsNullOrEmpty(hdpAwayLine) && hdpAwayLine != "-" ? hdpAwayLine : "0");

                        // --- FT OverUnder (_102001: Over, _102002: Under) ---
                        var (ouOverLine, overOddsStr) = GetOddsInfo("102001", "10201", "1021", "201");
                        var (ouUnderLine, underOddsStr) = GetOddsInfo("102002", "10202", "1022", "202");
                        string? ouLine = !string.IsNullOrEmpty(ouOverLine) && ouOverLine != "-" ? ouOverLine : (!string.IsNullOrEmpty(ouUnderLine) && ouUnderLine != "-" ? ouUnderLine : "2.5");

                        // --- FT 1X2 (_103001: Home, _103002: Draw, _103003: Away) ---
                        var (_, ft1x2HomeStr) = GetOddsInfo("103001", "10301", "1031", "301");
                        var (_, ft1x2DrawStr) = GetOddsInfo("103002", "10302", "1032", "302");
                        var (_, ft1x2AwayStr) = GetOddsInfo("103003", "10303", "1033", "303");

                        // --- 1H Handicap (_101011 / _181001: Home 1H, _101012 / _181002: Away 1H) ---
                        var (fhHdpHomeLine, fhHomeStr) = GetOddsInfo("101011", "181001", "10111", "11001", "111");
                        var (fhHdpAwayLine, fhAwayStr) = GetOddsInfo("101012", "181002", "10112", "11002", "112");
                        string? fhHdpLine = !string.IsNullOrEmpty(fhHdpHomeLine) && fhHdpHomeLine != "-" ? fhHdpHomeLine : (!string.IsNullOrEmpty(fhHdpAwayLine) && fhHdpAwayLine != "-" ? fhHdpAwayLine : "0");

                        // --- 1H OverUnder (_102011 / _182001: Over 1H, _102012 / _182002: Under 1H) ---
                        var (fhOuOverLine, fhOverStr) = GetOddsInfo("102011", "182001", "10211", "12001", "121");
                        var (fhOuUnderLine, fhUnderStr) = GetOddsInfo("102012", "182002", "10212", "12002", "122");
                        string? fhOuLine = !string.IsNullOrEmpty(fhOuOverLine) && fhOuOverLine != "-" ? fhOuOverLine : (!string.IsNullOrEmpty(fhOuUnderLine) && fhOuUnderLine != "-" ? fhOuUnderLine : "1.0");

                        // --- 1H 1X2 (_103011 / _183001, _103012 / _183002, _103013 / _183003) ---
                        var (_, fh1x2HomeStr) = GetOddsInfo("103011", "183001", "10311", "13001", "131");
                        var (_, fh1x2DrawStr) = GetOddsInfo("103012", "183002", "10312", "13002", "132");
                        var (_, fh1x2AwayStr) = GetOddsInfo("103013", "183003", "10313", "13003", "133");

                        var match = new MatchOdds
                        {
                            MatchId = $"UG_{eventId}",
                            HomeTeam = homeTeam,
                            AwayTeam = awayTeam,
                            League = league,
                            Status = matchTime != null && matchTime.IndexOf("Live", StringComparison.OrdinalIgnoreCase) >= 0 ? "Live" : "Scheduled",
                            MatchTime = matchTime
                        };

                        var odds = new OddsDetail
                        {
                            Source = SourceName,
                            UpdateTime = DateTime.Now,
                            
                            // FT Handicap & O/U
                            HandicapLine = hdpLine ?? "0",
                            HomeValue = ParseDecimalOdds(homeOddsStr),
                            AwayValue = ParseDecimalOdds(awayOddsStr),

                            OverUnderLine = ouLine ?? "2.5",
                            OverValue = ParseDecimalOdds(overOddsStr),
                            UnderValue = ParseDecimalOdds(underOddsStr),

                            // FT 1X2
                            Ft1X2Home = ParseDecimal1X2(ft1x2HomeStr),
                            Ft1X2Away = ParseDecimal1X2(ft1x2AwayStr),
                            Ft1X2Draw = ParseDecimal1X2(ft1x2DrawStr),

                            // 1H Handicap & O/U
                            FhHandicapLine = fhHdpLine ?? "0",
                            FhHomeValue = ParseDecimalOdds(fhHomeStr),
                            FhAwayValue = ParseDecimalOdds(fhAwayStr),

                            FhOverUnderLine = fhOuLine ?? "1.0",
                            FhOverValue = ParseDecimalOdds(fhOverStr),
                            FhUnderValue = ParseDecimalOdds(fhUnderStr),

                            // 1H 1X2
                            Fh1X2Home = ParseDecimal1X2(fh1x2HomeStr),
                            Fh1X2Away = ParseDecimal1X2(fh1x2AwayStr),
                            Fh1X2Draw = ParseDecimal1X2(fh1x2DrawStr)
                        };

                        match.OddsBySource[SourceName] = odds;
                        list.Add(match);
                    }
                    catch
                    {
                        // Đọc trận tiếp theo
                    }
                }
            }

            return list;
        }

        private static string CleanHtmlText(string str)
        {
            if (string.IsNullOrEmpty(str)) return string.Empty;
            var lines = str.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                           .Select(s => s.Trim())
                           .Where(s => !string.IsNullOrEmpty(s))
                           .ToArray();
            string name = lines.Length > 0 ? lines[0] : str.Trim();
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+\d+$", "").Trim();
            return name;
        }

        private decimal? ParseDecimalOdds(string? val)
        {
            if (string.IsNullOrEmpty(val) || val == "-") return null;
            val = val.Replace("+", "").Trim();
            var match = System.Text.RegularExpressions.Regex.Match(val, @"-?\d+(\.\d+)?");
            if (match.Success && decimal.TryParse(match.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal result))
            {
                return result;
            }
            return null;
        }

        private decimal? ParseDecimal1X2(string? val)
        {
            if (string.IsNullOrEmpty(val) || val == "-") return null;
            val = val.Replace("+", "").Trim();
            var match = System.Text.RegularExpressions.Regex.Match(val, @"-?\d+(\.\d+)?");
            if (match.Success && decimal.TryParse(match.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal result))
            {
                // Kèo 1X2 (Châu Âu) luôn giữ nguyên tỷ lệ Decimal chuẩn
                return result;
            }
            return null;
        }
    }

    public class UgMatchDto
    {
        public string eventId { get; set; } = "";
        public string homeTeam { get; set; } = "";
        public string awayTeam { get; set; } = "";
        public string league { get; set; } = "";
        public string matchTime { get; set; } = "";
        public string? ftHdpLine { get; set; }
        public string? ftHomeOdds { get; set; }
        public string? ftAwayOdds { get; set; }
        public string? ftOuLine { get; set; }
        public string? ftOverOdds { get; set; }
        public string? ftUnderOdds { get; set; }
        public string? ft1x2Home { get; set; }
        public string? ft1x2Away { get; set; }
        public string? ft1x2Draw { get; set; }
        public string? fhHdpLine { get; set; }
        public string? fhHomeOdds { get; set; }
        public string? fhAwayOdds { get; set; }
        public string? fhOuLine { get; set; }
        public string? fhOverOdds { get; set; }
        public string? fhUnderOdds { get; set; }
        public string? fh1x2Home { get; set; }
        public string? fh1x2Away { get; set; }
        public string? fh1x2Draw { get; set; }
    }
}
