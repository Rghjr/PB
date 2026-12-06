using Attractions.DTOs;
using Attractions.Models;

namespace Attractions.Tests;

public class PricingAndDiscountsTests
{
    [Theory]
    [InlineData(TicketCategory.Adult, 0)]
    [InlineData(TicketCategory.Child, 50)]
    [InlineData(TicketCategory.YouthOrStudent, 30)]
    [InlineData(TicketCategory.Senior, 25)]
    [InlineData(TicketCategory.PersonWithDisability, 50)]
    public void GetCategoryDiscountPercent_ReturnsExpectedRate(TicketCategory category, decimal expectedPercent)
    {
        decimal actual = TicketDiscountPolicy.GetCategoryDiscountPercent(category);
        Assert.Equal(expectedPercent, actual);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 5)]
    [InlineData(7, 5)]
    [InlineData(8, 10)]
    [InlineData(15, 10)]
    public void GetExtraGroupDiscountPercent_AppliesCorrectTier(int participantsCount, decimal expectedPercent)
    {
        decimal actual = TicketDiscountPolicy.GetExtraGroupDiscountPercent(participantsCount);
        Assert.Equal(expectedPercent, actual);
    }

    [Theory]
    [InlineData(8, TicketCategory.Child)]
    [InlineData(12, TicketCategory.Child)]
    [InlineData(13, TicketCategory.YouthOrStudent)]
    [InlineData(26, TicketCategory.YouthOrStudent)]
    [InlineData(27, TicketCategory.Adult)]
    [InlineData(64, TicketCategory.Adult)]
    [InlineData(65, TicketCategory.Senior)]
    public void ClassifyByAge_AssignsExpectedTicketCategory(int age, TicketCategory expectedCategory)
    {
        Assert.Equal(expectedCategory, TicketDiscountPolicy.ClassifyByAge(age));
    }

    [Fact]
    public void CalculatePriceBreakdown_CombinesCategoryAndGroupDiscounts()
    {
        // Cena bazowa pakietu: 100 zł / os.
        // Grupa 4-osobowa: 2 dorosłych (2 * 100 = 200), 1 dziecko -50% (50), 1 senior -25% (75) => suma po ulgach = 325 zł.
        // Dodatkowy rabat grupowy dla 4 osób (-5%): 325 * 0.05 = 16.25 zł => końcowa kwota = 308.75 zł.
        var group = new ParticipantGroupBreakdown(
            adultsCount: 2,
            childrenCount: 1,
            youthOrStudentsCount: 0,
            seniorsCount: 1,
            disabledCount: 0);

        var result = PackagePriceBreakdown.Calculate(100m, group);

        Assert.Equal(4, result.TotalParticipants);
        Assert.Equal(400m, result.RegularGrossTotal);
        Assert.Equal(325m, result.SubtotalAfterCategoryDiscounts);
        Assert.Equal(75m, result.CategoryDiscountsSavings);
        Assert.Equal(5m, result.ExtraGroupDiscountPercent);
        Assert.Equal(16.25m, result.ExtraGroupDiscountAmount);
        Assert.Equal(308.75m, result.FinalTotalPrice);
        Assert.Equal(91.25m, result.TotalSavings);
    }

    [Fact]
    public void OfferConfiguration_CalculatesTotalPriceWithoutMutatingBaseOfferPrice()
    {
        var baseAddon = new Addon(1, "Audioprzewodnik", "Opis", 20m);
        var baseOffer = new Offer(1, 1, "Komnaty Królewskie", "Opis", 80m, DateTime.Today, addons: new[] { baseAddon });

        var relatedAddon = new Addon(2, "Katalog wystawy", "Opis", 15m);
        var relatedOffer = new Offer(2, 1, "Skarbiec Koronny", "Opis", 50m, DateTime.Today, addons: new[] { relatedAddon });

        var configuration = new OfferConfiguration(
            baseOffer,
            selectedAddons: new[] { baseAddon },
            selectedRelatedOffers: new[] { new SelectedRelatedOffer(relatedOffer, new[] { relatedAddon }) });

        Assert.Equal(80m, baseOffer.Price);
        Assert.Equal(20m, configuration.BaseAddonsPrice);
        Assert.Equal(50m, configuration.RelatedOffersBasePrice);
        Assert.Equal(15m, configuration.RelatedOffersAddonsPrice);
        Assert.Equal(165m, configuration.TotalPrice);
    }

    [Fact]
    public void FromParticipantProfile_MapsAgesAndDisabilityDiscountsCorrectly()
    {
        var profile = new ParticipantProfile(
            participantAges: new[] { 38, 68, 20, 10 },
            requiresWheelchairAccess: true,
            disabledParticipantsCount: 1);

        var breakdown = profile.ToGroupBreakdown();

        Assert.Equal(4, breakdown.TotalCount);
        Assert.Equal(0, breakdown.AdultsCount); // 1 dorosły przesunięty do puli ulgi OzN (-50%)
        Assert.Equal(1, breakdown.DisabledCount);
        Assert.Equal(1, breakdown.SeniorsCount);
        Assert.Equal(1, breakdown.YouthOrStudentsCount);
        Assert.Equal(1, breakdown.ChildrenCount);
    }
}
