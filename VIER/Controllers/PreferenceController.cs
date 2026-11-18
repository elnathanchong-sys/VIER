using Microsoft.AspNetCore.Mvc;

namespace VIER.Controllers;
public class PreferenceController : Controller
{
    // Language
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string code, string? returnUrl)
    {
        // only accept languages we actually have
        if (Helper.Languages.ContainsKey(code))
        {
            Response.Cookies.Append("vier-lang", code, new CookieOptions
            {
                Expires = DateTimeOffset.Now.AddYears(1), // remember for one year
                IsEssential = true
            });
        }

        return LocalRedirect(SafeReturn(returnUrl));
    }

    // Currency
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SetCurrency(string code, string? returnUrl)
    {
        if (Helper.Currencies.ContainsKey(code))
        {
            Response.Cookies.Append("vier-currency", code, new CookieOptions
            {
                Expires = DateTimeOffset.Now.AddYears(1),
                IsEssential = true
            });
        }

        return LocalRedirect(SafeReturn(returnUrl));
    }
    private string SafeReturn(string? returnUrl)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/";
    }
}
