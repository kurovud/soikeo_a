using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;

namespace SoiKeoApp.Crawlers
{
    public abstract class BaseCrawler
    {
        public List<string> Logs { get; } = new List<string>();

        public void AddLog(string message)
        {
            lock (Logs)
            {
                Logs.Add($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}");
                if (Logs.Count > 500)
                {
                    Logs.RemoveAt(0);
                }
            }
        }

        protected static readonly List<string> UserAgents = new List<string>
        {
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:122.0) Gecko/20100101 Firefox/122.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Edge/122.0.0.0 Safari/537.36"
        };

        protected static readonly Random Rnd = new Random();

        // Danh sách proxy giả lập. Có thể điền thêm IP:Port
        public static List<string> ProxyList { get; set; } = new List<string>();

        // Cookie để bypass Cloudflare / xác thực trên các trang sportsbook
        private string _cookieHeader = string.Empty;
        public string CookieHeader
        {
            get => _cookieHeader;
            set => _cookieHeader = CleanCookieHeader(value);
        }

        private string CleanCookieHeader(string cookie)
        {
            if (string.IsNullOrEmpty(cookie)) return string.Empty;
            
            var parts = cookie.Split(';');
            var cleanParts = new List<string>();
            
            foreach (var part in parts)
            {
                var trimmed = part.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;
                
                if (trimmed.StartsWith("HttpOnly", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("SameSite", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Secure", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Path=", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Domain=", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Expires=", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Max-Age=", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                
                cleanParts.Add(trimmed);
            }
            
            return string.Join("; ", cleanParts);
        }

        protected HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler();
            
            if (ProxyList != null && ProxyList.Count > 0)
            {
                try
                {
                    string proxyUri = ProxyList[Rnd.Next(ProxyList.Count)];
                    handler.Proxy = new WebProxy(proxyUri);
                    handler.UseProxy = true;
                }
                catch
                {
                    // Bỏ qua lỗi proxy cấu hình sai
                }
            }

            var client = new HttpClient(handler);
            client.DefaultRequestHeaders.Clear();
            client.DefaultRequestHeaders.Add("User-Agent", UserAgents[Rnd.Next(UserAgents.Count)]);
            client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8");
            
            if (!string.IsNullOrEmpty(CookieHeader))
            {
                client.DefaultRequestHeaders.Add("Cookie", CookieHeader);
            }

            client.Timeout = TimeSpan.FromSeconds(8);
            return client;
        }
    }
}
