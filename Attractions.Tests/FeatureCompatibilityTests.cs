using Attractions.Data;
using Attractions.DTOs;
using Attractions.Models;

namespace Attractions.Tests;

public class FeatureCompatibilityTests : IsolatedStateTestBase
{
    [Fact]
    public void Offer_InheritsAttractionFeatures_AndOverridesSpecificOnes()
    {
        var attraction = new Attraction(
            id: 1,
            name: "Kopalnia Soli",
            description: "Opis",
            location: "Wieliczka",
            maxParticipants: 30,
            features: new[]
            {
                new FeatureAssignment(1, "true"),   // Dostępność dla wózków
                new FeatureAssignment(2, "0"),      // Minimalny wiek = 0
                new FeatureAssignment(5, "Niski")   // Sprawność fizyczna = Niski
            });

        var miningRoute = new Offer(
            id: 10,
            attractionId: 1,
            name: "Podziemna Trasa Górnicza",
            description: "Wymagająca trasa",
            price: 110m,
            date: DateTime.Today,
            features: new[]
            {
                new FeatureAssignment(1, "false"),  // Nadpisuje dostępność wózków na Nie
                new FeatureAssignment(2, "10"),     // Nadpisuje minimalny wiek na 10 lat
                new FeatureAssignment(5, "Wysoki")  // Nadpisuje sprawność na Wysoki
            });

        var childAndWheelchairProfile = new ParticipantProfile(
            participantAges: new[] { 35, 8 },
            requiresWheelchairAccess: true,
            maxPhysicalDemand: "Średni");

        var report = miningRoute.ValidateAgainst(childAndWheelchairProfile, attraction, null, InMemoryData.Features);

        Assert.False(report.IsCompatible);
        Assert.Contains(report.UnmetRequirements, u => u.FeatureId == 1); // Wózek inwalidzki
        Assert.Contains(report.UnmetRequirements, u => u.FeatureId == 2); // Minimalny wiek 10 lat (dziecko ma 8)
        Assert.Contains(report.UnmetRequirements, u => u.FeatureId == 5); // Wysoki wysiłek > Średni
    }

    [Fact]
    public void Addon_ProvideAccommodation_ResolvesWheelchairBarrier()
    {
        var attraction = new Attraction(1, "Kopiec Kościuszki", "Opis", "Kraków", maxParticipants: 30);
        var offer = new Offer(
            id: 1,
            attractionId: 1,
            name: "Wejście na szczyt kopca",
            description: "Kręta ścieżka",
            price: 30m,
            date: DateTime.Today,
            features: new[] { new FeatureAssignment(1, "false") });

        var meleksAddon = new Addon(
            id: 100,
            name: "Podjazd meleksem elektrycznym",
            description: "Transport dla OzN",
            price: 15m,
            featureModifiers: new[]
            {
                new FeatureAssignment(1, "true", AddonEffectMode.ProvideAccommodation)
            });

        var profile = new ParticipantProfile(
            participantAges: new[] { 40 },
            requiresWheelchairAccess: true);

        var withoutAddon = offer.ValidateAgainst(profile, attraction, selectedAddons: null, InMemoryData.Features);
        var withAddon = offer.ValidateAgainst(profile, attraction, selectedAddons: new[] { meleksAddon }, InMemoryData.Features);

        Assert.False(withoutAddon.IsCompatible);
        Assert.True(withAddon.IsCompatible);
    }

    [Fact]
    public void OfferConfiguration_AggregatesStrictestRequirements_AndDetectsGroupConflict()
    {
        var attraction = new Attraction(1, "Zamek na Wawelu", "Opis", "Kraków", maxParticipants: 30);
        InMemoryData.Attractions.Add(attraction);

        // Oferta główna: dokładnie dla 4 osób, min. wiek 12 lat
        var baseOffer = new Offer(
            id: 1,
            attractionId: 1,
            name: "Królewska Gra Zamkowa 4-os.",
            description: "Gra",
            price: 90m,
            date: DateTime.Today,
            minParticipants: 4,
            maxParticipants: 4,
            features: new[] { new FeatureAssignment(2, "12") });

        // Oferta powiązana z wykluczającym się limitem min. 6 osób
        var conflictingRelated = new Offer(
            id: 2,
            attractionId: 1,
            name: "Warsztat grupowy 6-12 os.",
            description: "Warsztat",
            price: 50m,
            date: DateTime.Today,
            minParticipants: 6,
            maxParticipants: 12);

        InMemoryData.Offers.AddRange(new[] { baseOffer, conflictingRelated });

        var config = new OfferConfiguration(
            baseOffer,
            selectedRelatedOffers: new[] { new SelectedRelatedOffer(conflictingRelated) });

        var profile = new ParticipantProfile(new[] { 25, 26, 28, 30 });
        var report = config.ValidateAgainst(profile, InMemoryData.Features, id => attraction);

        Assert.False(report.IsCompatible);
        Assert.Contains(report.UnmetRequirements, u => u.FeatureId == -3); // Sprzeczność limitów grupowych
    }
}
