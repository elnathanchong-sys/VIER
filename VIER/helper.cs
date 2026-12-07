using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using System.Globalization;
using System.Security.Claims;

namespace VIER;

public class Helper(IHttpContextAccessor ct)
{
    // Password Hasher
    private readonly PasswordHasher<object> ph = new();
    public string HashPassword(string password)
    {
        return ph.HashPassword(0, password);
    }

    public bool VerifyPassword(string hash, string password)
    {
        return ph.VerifyHashedPassword(0, hash, password)
               == PasswordVerificationResult.Success;
    }

    public async Task SignIn(string email, string name, string role, bool rememberMe)
    {
        // Claim, identity and principal
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, email), // Store user email
            new(ClaimTypes.Name, name),             // Store user name (shown in the header)
            new(ClaimTypes.Role, role),             // Store user role
        ];

        ClaimsIdentity identity = new(claims, "Cookies");

        ClaimsPrincipal principal = new(identity);

        // Remember Me
        AuthenticationProperties properties = new()
        {
            IsPersistent = rememberMe,
        };

        // Sign in
        await ct.HttpContext!.SignInAsync(principal, properties);
    }

    //Sign out
    public async Task SignOut()
    {
        await ct.HttpContext!.SignOutAsync();
    }

    public static readonly Dictionary<string, string> Languages = new()
    {
        ["en"] = "English",
        ["ms"] = "Bahasa Melayu",
        ["zh"] = "中文",
    };

    private static readonly Dictionary<string, Dictionary<string, string>> Translations = new()
    {
        ["en"] = new()
        {
            ["Hotels"] = "Hotels",
            ["Rooms"] = "Rooms",
            ["Dining"] = "Dining",
            ["Offers"] = "Offers",
            ["Brands"] = "Brands",
            ["About"] = "About",
            ["Language"] = "Language",
            ["Currency"] = "Currency",
            ["Register"] = "Register",
            ["SignIn"] = "Sign In",
            ["SignOut"] = "Sign Out",
            ["ManageBooking"] = "Manage Booking",
            ["RoomType"] = "Room type",
            ["AnyRoom"] = "Any room type",
            ["Guests"] = "Guests",
            ["Search"] = "Search",
            ["Explore"] = "Explore",
            ["Support"] = "Support",
            ["ContactUs"] = "Contact us",
            ["ReportProblem"] = "Report a problem",
            ["Rights"] = "All rights reserved.",
            ["StaffLogin"] = "Staff login",
            ["OurRooms"] = "Our rooms",
            ["PerNight"] = "per night",
            ["ViewRates"] = "View rates",
        },
        ["ms"] = new()
        {
            ["Hotels"] = "Hotel",
            ["Rooms"] = "Bilik",
            ["Dining"] = "Santapan",
            ["Offers"] = "Tawaran",
            ["Brands"] = "Jenama",
            ["About"] = "Tentang",
            ["Language"] = "Bahasa",
            ["Currency"] = "Mata wang",
            ["Register"] = "Daftar",
            ["SignIn"] = "Log Masuk",
            ["SignOut"] = "Log Keluar",
            ["ManageBooking"] = "Urus Tempahan",
            ["RoomType"] = "Jenis bilik",
            ["AnyRoom"] = "Semua jenis bilik",
            ["Guests"] = "Tetamu",
            ["Search"] = "Cari",
            ["Explore"] = "Terokai",
            ["Support"] = "Bantuan",
            ["ContactUs"] = "Hubungi kami",
            ["ReportProblem"] = "Laporkan masalah",
            ["Rights"] = "Hak cipta terpelihara.",
            ["StaffLogin"] = "Log masuk staf",
            ["OurRooms"] = "Bilik kami",
            ["PerNight"] = "satu malam",
            ["ViewRates"] = "Lihat harga",
        },
        ["zh"] = new()
        {
            ["Hotels"] = "酒店",
            ["Rooms"] = "客房",
            ["Dining"] = "餐饮",
            ["Offers"] = "优惠",
            ["Brands"] = "品牌",
            ["About"] = "关于我们",
            ["Language"] = "语言",
            ["Currency"] = "货币",
            ["Register"] = "注册",
            ["SignIn"] = "登录",
            ["SignOut"] = "登出",
            ["ManageBooking"] = "管理预订",
            ["RoomType"] = "房型",
            ["AnyRoom"] = "所有房型",
            ["Guests"] = "住客",
            ["Search"] = "搜索",
            ["Explore"] = "探索",
            ["Support"] = "帮助",
            ["ContactUs"] = "联系我们",
            ["ReportProblem"] = "报告问题",
            ["Rights"] = "版权所有。",
            ["StaffLogin"] = "员工登录",
            ["OurRooms"] = "我们的客房",
            ["PerNight"] = "每晚",
            ["ViewRates"] = "查看价格",
        },
    };

    public string CurrentLanguage()
    {
        var lang = ct.HttpContext?.Request.Cookies["vier-lang"];
        return lang != null && Languages.ContainsKey(lang) ? lang : "en";
    }

    public string T(string key)
    {
        var words = Translations[CurrentLanguage()];
        return words.TryGetValue(key, out var text) ? text : Translations["en"].GetValueOrDefault(key, key);
    }

    public static readonly Dictionary<string, decimal> Currencies = new()
    {
        ["MYR"] = 1.00m,
        ["SGD"] = 0.30m,
        ["USD"] = 0.23m,
        ["CNY"] = 1.65m,
        ["EUR"] = 0.21m,
    };

    public string CurrentCurrency()
    {
        var code = ct.HttpContext?.Request.Cookies["vier-currency"];
        return code != null && Currencies.ContainsKey(code) ? code : "MYR";
    }

    public static string RM(decimal amount)
    {
        return "RM " + amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
    }

    public string Money(decimal amountInMyr)
    {
        string code = CurrentCurrency();
        if (code == "MYR") return RM(amountInMyr);
        decimal converted = Math.Round(amountInMyr * Currencies[code], 2);
        return code + " " + converted.ToString("#,##0.00", CultureInfo.InvariantCulture);
    }
}
