using System.Collections.Generic;
using System.Threading.Tasks;
using SoiKeoApp.Models;

namespace SoiKeoApp.Crawlers
{
    public interface IOddsCrawler
    {
        string SourceName { get; }
        Task<List<MatchOdds>> FetchOddsAsync(bool useMock = true);
        List<string> Logs { get; }
        void AddLog(string message);
    }
}
