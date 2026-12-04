using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using MindCare.Web.Resources;

namespace MindCare.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData("en", "Overview", "Early screening. Human-led care.")]
    [InlineData("hi", "अवलोकन", "छोटी जाँच। सार्थक सहयोग।")]
    [InlineData("pa", "ਸੰਖੇਪ", "ਛੋਟੀ ਜਾਂਚ। ਸਹੀ ਸਹਾਇਤਾ।")]
    public void SharedResource_ResolvesRealLocalizedStrings_NotRawKeys(
        string culture,
        string expectedOverview,
        string expectedHeroTitle)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization();
        var sp = services.BuildServiceProvider();
        var localizer = sp.GetRequiredService<IStringLocalizer<SharedResource>>();

        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            var overview = localizer["Nav_Overview"];
            var heroTitle = localizer["Hero_Title"];

            Assert.False(overview.ResourceNotFound, $"Resource not found for culture {culture}");
            Assert.False(heroTitle.ResourceNotFound, $"Hero_Title not found for culture {culture}");
            Assert.Equal(expectedOverview, overview.Value);
            Assert.Equal(expectedHeroTitle, heroTitle.Value);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }
}
