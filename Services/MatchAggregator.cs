using System;
using System.Collections.Generic;
using System.Linq;
using SoiKeoApp.Models;

namespace SoiKeoApp.Services
{
    public class MatchAggregator
    {
        private const double SimilarityThreshold = 0.75; // Ngưỡng trùng khớp tên đội bóng

        public List<MatchOdds> Aggregate(
            List<MatchOdds> sabaMatches,
            List<MatchOdds> cmdMatches,
            List<MatchOdds> ugMatches)
        {
            var consolidated = new List<MatchOdds>();

            // Gộp trận đấu của SABA
            AddOrMerge(consolidated, sabaMatches, "SABA");

            // Gộp trận đấu của CMD
            AddOrMerge(consolidated, cmdMatches, "CMD");

            // Gộp trận đấu của UG
            AddOrMerge(consolidated, ugMatches, "UG");

            return consolidated;
        }

        private void AddOrMerge(List<MatchOdds> consolidated, List<MatchOdds> incoming, string sourceName)
        {
            if (incoming == null) return;

            foreach (var match in incoming)
            {
                // 1. Tìm trận đã có theo GroupId hoặc thuật toán so khớp tên đội
                MatchOdds? matchedGroup = null;
                if (!string.IsNullOrEmpty(match.GroupId))
                {
                    matchedGroup = consolidated.FirstOrDefault(x => 
                        x.GroupId == match.GroupId || 
                        (x.OddsBySource.TryGetValue(sourceName, out var existingOdds) && existingOdds.GroupId == match.GroupId));
                }

                if (matchedGroup == null)
                {
                    matchedGroup = FindBestMatch(consolidated, match, sourceName);
                }

                if (matchedGroup != null)
                {
                    if (!string.IsNullOrEmpty(match.GroupId) && string.IsNullOrEmpty(matchedGroup.GroupId))
                    {
                        matchedGroup.GroupId = match.GroupId;
                    }

                    if (match.OddsBySource.TryGetValue(sourceName, out var odds))
                    {
                        matchedGroup.OddsBySource[sourceName] = odds;
                    }
                    // Cập nhật thông tin nếu trận đấu thuộc trạng thái Live
                    if (match.Status == "Live")
                    {
                        matchedGroup.Status = "Live";
                        matchedGroup.MatchTime = match.MatchTime;
                    }
                }
                else
                {
                    string stableId = !string.IsNullOrEmpty(match.MatchId) 
                        ? match.MatchId 
                        : $"{match.League}_{match.HomeTeam}_{match.AwayTeam}".ToLowerInvariant();

                    var newGroup = new MatchOdds
                    {
                        MatchId = stableId,
                        GroupId = match.GroupId,
                        HomeTeam = match.HomeTeam,
                        AwayTeam = match.AwayTeam,
                        League = match.League,
                        Status = match.Status,
                        MatchTime = match.MatchTime
                    };
                    if (match.OddsBySource.TryGetValue(sourceName, out var odds))
                    {
                        newGroup.OddsBySource[sourceName] = odds;
                    }
                    consolidated.Add(newGroup);
                }
            }
        }

        private MatchOdds? FindBestMatch(List<MatchOdds> existing, MatchOdds target, string sourceName)
        {
            string targetHome = NormalizeName(target.HomeTeam);
            string targetAway = NormalizeName(target.AwayTeam);

            if (string.IsNullOrEmpty(targetHome) || string.IsNullOrEmpty(targetAway)) return null;

            MatchOdds? bestDirectMatch = null;
            double bestScore = 0;

            foreach (var ext in existing)
            {
                // NẾU dòng đã có kèo từ sàn này rồi (ví dụ đã có kèo SABA), tuyệt đối không gộp trận SABA thứ 2 vào đây
                if (ext.OddsBySource.ContainsKey(sourceName))
                {
                    continue;
                }

                string extHome = NormalizeName(ext.HomeTeam);
                string extAway = NormalizeName(ext.AwayTeam);

                if (string.IsNullOrEmpty(extHome) || string.IsNullOrEmpty(extAway)) continue;

                // 1. So khớp CÙNG CHIỀU chủ - khách (Home-Home, Away-Away)
                double homeScore = GetTeamSimilarity(extHome, targetHome);
                double awayScore = GetTeamSimilarity(extAway, targetAway);

                // 2. So khớp ĐẢO CHIỀU chủ - khách (Home-Away, Away-Home) để phát hiện trận lượt đi/lượt về
                double crossHome = GetTeamSimilarity(extHome, targetAway);
                double crossAway = GetTeamSimilarity(extAway, targetHome);
                double crossAvg = (crossHome + crossAway) / 2.0;
                double directAvg = (homeScore + awayScore) / 2.0;

                // Nếu có dấu hiệu đảo sân (crossAvg >= directAvg) hoặc một trong hai đội có điểm quá thấp (< 0.65)
                // Tuyệt đối không gộp để tránh sai lệch trận lượt đi và lượt về
                if (crossAvg >= directAvg || homeScore < 0.65 || awayScore < 0.65)
                {
                    continue;
                }

                if (directAvg >= SimilarityThreshold)
                {
                    // Điểm thưởng nếu trùng tên Giải đấu (League)
                    double bonus = 0;
                    if (!string.IsNullOrEmpty(ext.League) && !string.IsNullOrEmpty(target.League))
                    {
                        string extLeague = NormalizeName(ext.League);
                        string targetLeague = NormalizeName(target.League);
                        if (!string.IsNullOrEmpty(extLeague) && !string.IsNullOrEmpty(targetLeague))
                        {
                            double leagueSim = GetTeamSimilarity(extLeague, targetLeague);
                            if (leagueSim >= 0.65)
                            {
                                bonus += 0.08 * leagueSim;
                            }
                        }
                    }

                    double totalScore = directAvg + bonus;
                    if (totalScore > bestScore)
                    {
                        bestScore = totalScore;
                        bestDirectMatch = ext;
                    }
                }
            }

            // Chỉ map khi cùng thứ tự chủ - khách
            return bestDirectMatch;
        }

        private static double GetTeamSimilarity(string t1, string t2)
        {
            if (string.IsNullOrEmpty(t1) || string.IsNullOrEmpty(t2)) return 0.0;
            if (t1 == t2) return 1.0;

            double jw = GetJaroWinklerSimilarity(t1, t2);

            // Nếu một bên chứa toàn bộ tên của bên kia (ví dụ "inter milan" chứa "inter", "roma" nằm trong "as roma")
            if (t1.Contains(t2) || t2.Contains(t1))
            {
                double lenRatio = (double)Math.Min(t1.Length, t2.Length) / Math.Max(t1.Length, t2.Length);
                if (lenRatio >= 0.35)
                {
                    jw = Math.Max(jw, 0.85 + (0.10 * lenRatio));
                }
            }

            return jw;
        }

        private string NormalizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string normalized = RemoveDiacritics(name).ToLowerInvariant();
            
            // Loại bỏ các từ khóa tiền tố/hậu tố phổ biến trong bóng đá (không loại bỏ tên riêng như united, city)
            string[] toRemove = { 
                "fc", "club", "clb", "sc", "ac", "cd", "cf", "afc", "fk", "sk", "pfc", 
                "u23", "u21", "u20", "u19", "u18", "u17", "youth", "women", "nu", 
                "ban mau", "chinh thuc", "sp", "rj", "mg", "ce", "go", "mt", "pe", "ba"
            };

            var chars = normalized.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray();
            normalized = new string(chars);

            var tokens = normalized.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                   .Where(t => !toRemove.Contains(t))
                                   .ToList();

            return string.Join(" ", tokens);
        }

        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            text = text.Replace("đ", "d").Replace("Đ", "D");
            var normalizedString = text.Normalize(System.Text.NormalizationForm.FormD);
            var stringBuilder = new System.Text.StringBuilder(capacity: normalizedString.Length);

            for (int i = 0; i < normalizedString.Length; i++)
            {
                char c = normalizedString[i];
                var unicodeCategory = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }

        public static double GetJaroWinklerSimilarity(string s1, string s2)
        {
            if (s1 == s2) return 1.0;
            if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2)) return 0.0;

            int len1 = s1.Length;
            int len2 = s2.Length;
            int matchDistance = Math.Max(len1, len2) / 2 - 1;
            bool[] hash_s1 = new bool[len1];
            bool[] hash_s2 = new bool[len2];

            int matches = 0;
            for (int i = 0; i < len1; i++)
            {
                for (int j = Math.Max(0, i - matchDistance); j < Math.Min(len2, i + matchDistance + 1); j++)
                {
                    if (s1[i] == s2[j] && !hash_s2[j])
                    {
                        hash_s1[i] = true;
                        hash_s2[j] = true;
                        matches++;
                        break;
                    }
                }
            }

            if (matches == 0) return 0.0;

            double t = 0.0;
            int point = 0;
            for (int i = 0; i < len1; i++)
            {
                if (hash_s1[i])
                {
                    while (!hash_s2[point]) point++;
                    if (s1[i] != s2[point]) t += 0.5;
                    point++;
                }
            }

            double jaro = ((double)matches / len1 + (double)matches / len2 + (matches - t) / matches) / 3.0;

            if (jaro > 0.7)
            {
                int prefix = 0;
                for (int i = 0; i < Math.Min(s1.Length, Math.Min(s2.Length, 4)); i++)
                {
                    if (s1[i] == s2[i]) prefix++;
                    else break;
                }
                jaro += prefix * 0.1 * (1.0 - jaro);
            }

            return jaro;
        }
    }
}
