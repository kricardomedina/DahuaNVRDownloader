using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace DahuaNVR.Helpers; public static class DigestAuthHelper
{
    public static AuthenticationHeaderValue CreateDigestAuthHeader(
        string method, string uri, string username, string password, string wwwAuthenticateHeader)
    {
        var values = wwwAuthenticateHeader.Replace("Digest ", "")
                                          .Split(',')
                                          .Select(v => v.Trim().Split('='))
                                          .ToDictionary(v => v[0], v => v[1].Trim('"'));

        var realm = values["realm"];
        var nonce = values["nonce"];
        var qop = values.ContainsKey("qop") ? values["qop"] : null;
        var opaque = values.ContainsKey("opaque") ? values["opaque"] : null;

        var ha1 = MD5Hash($"{username}:{realm}:{password}");
        var ha2 = MD5Hash($"{method}:{uri}");
        var nc = "00000001";
        var cnonce = Guid.NewGuid().ToString("N");

        string response;
        if (!string.IsNullOrEmpty(qop))
        {
            response = MD5Hash($"{ha1}:{nonce}:{nc}:{cnonce}:{qop}:{ha2}");
        }
        else
        {
            response = MD5Hash($"{ha1}:{nonce}:{ha2}");
        }

 
        var header = $"username=\"{username}\", realm=\"{realm}\", nonce=\"{nonce}\", uri=\"{uri}\", " +
         $"response=\"{response}\"" +
         (qop != null ? $", qop=\"{qop}\", nc={nc}, cnonce=\"{cnonce}\"" : "") +
         (opaque != null ? $", opaque=\"{opaque}\"" : "") +
         (values.ContainsKey("algorithm") ? $", algorithm={values["algorithm"]}" : "");


        return new AuthenticationHeaderValue("Digest", header);
    }

    private static string MD5Hash(string input)
    {
        using var md5 = System.Security.Cryptography.MD5.Create();
        var hash = md5.ComputeHash(System.Text.Encoding.ASCII.GetBytes(input));
        return string.Concat(hash.Select(b => b.ToString("x2")));
    }

    public static AuthenticationHeaderValue CreateDigestAuthHeaderDahua(
string method, string uri, string username, string password, string wwwAuthenticateHeader)
    {
        var values = wwwAuthenticateHeader.Replace("Digest ", "")
                                          .Split(',')
                                          .Select(v => v.Trim().Split('='))
                                          .ToDictionary(v => v[0], v => v[1].Trim('"'));

        var realm = values["realm"];
        var nonce = values["nonce"];
        var qop = values.ContainsKey("qop") ? values["qop"] : null;
        var opaque = values.ContainsKey("opaque") ? values["opaque"] : null;
        var algorithm = values.ContainsKey("algorithm") ? values["algorithm"] : "MD5";

        var ha1 = MD5Hash2($"{username}:{realm}:{password}");
        var ha2 = MD5Hash2($"{method}:{uri}");
        var nc = "00000001";
        var cnonce = GenerateCnonce(8); // 8 caracteres aleatorios

        string response;
        if (!string.IsNullOrEmpty(qop))
        {
            response = MD5Hash2($"{ha1}:{nonce}:{nc}:{cnonce}:{qop}:{ha2}");
        }
        else
        {
            response = MD5Hash2($"{ha1}:{nonce}:{ha2}");
        }

        var header = $"username=\"{username}\", realm=\"{realm}\", nonce=\"{nonce}\", uri=\"{uri}\", " +
                     $"algorithm=\"{algorithm}\", " +
                     (qop != null ? $"qop={qop}, nc={nc}, cnonce=\"{cnonce}\", " : "") +
                     $"response=\"{response}\"" +
                     (opaque != null ? $", opaque=\"{opaque}\"" : "");

        return new AuthenticationHeaderValue("Digest", header);
    }

    private static string GenerateCnonce(int length)
    {
        const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var rnd = new Random();
        return new string(Enumerable.Repeat(chars, length)
            .Select(s => s[rnd.Next(s.Length)]).ToArray());
    }

    private static string MD5Hash2(string input)
    {
        using var md5 = System.Security.Cryptography.MD5.Create();
        var hash = md5.ComputeHash(System.Text.Encoding.ASCII.GetBytes(input));
        return string.Concat(hash.Select(b => b.ToString("x2")));
    }

}
