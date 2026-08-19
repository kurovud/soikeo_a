using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using Newtonsoft.Json;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace SoiKeoApp.Crawlers
{
    public class JwtHelper
    {
        public static string GenerateCompressedJwt(object userData, string secretKey, int expireMinutes = 60, int clockSkewSeconds = 60)
        {
            // 1. Convert userData to JSON string
            string jsonString = userData is string str ? str : JsonConvert.SerializeObject(userData);

            // 2. Compress JSON using GZip
            byte[] compressedBytes;
            using (var memoryStream = new MemoryStream())
            {
                using (var gzipStream = new GZipStream(memoryStream, CompressionMode.Compress))
                {
                    byte[] rawBytes = Encoding.UTF8.GetBytes(jsonString);
                    gzipStream.Write(rawBytes, 0, rawBytes.Length);
                }
                compressedBytes = memoryStream.ToArray();
            }

            // 3. Encode GZip byte array using Latin-1 (ISO-8859-1)
            string userClaimValue = Encoding.GetEncoding("ISO-8859-1").GetString(compressedBytes);

            // 4. Calculate Unix Timestamps
            long iat = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long nbf = iat - clockSkewSeconds;
            long exp = iat + (expireMinutes * 60);

            // 5. Build JWT Security Key and Credentials
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            // 6. Build JWT Header & Payload
            var header = new JwtHeader(credentials);
            var payload = new JwtPayload
            {
                { "user", userClaimValue },
                { "nbf", nbf },
                { "exp", exp },
                { "iat", iat }
            };

            // 7. Write JWT Token
            var token = new JwtSecurityToken(header, payload);
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public static string GenerateRS256Token(string claims, int expireHours = 1)
        {
            long iat = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long nbf = iat - 60;
            long exp = iat + (expireHours * 3600);

            using (var rsa = System.Security.Cryptography.RSA.Create(2048))
            {
                var securityKey = new RsaSecurityKey(rsa);
                var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.RsaSha256);

                var header = new JwtHeader(credentials);
                var payload = new JwtPayload
                {
                    { "claims", claims },
                    { "nbf", nbf },
                    { "exp", exp },
                    { "iat", iat },
                    { "iss", "Orca" },
                    { "aud", "AccountRelation" }
                };

                var token = new JwtSecurityToken(header, payload);
                return new JwtSecurityTokenHandler().WriteToken(token);
            }
        }
    }
}
