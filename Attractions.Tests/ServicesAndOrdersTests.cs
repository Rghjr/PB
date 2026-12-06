using Attractions.Data;
using Attractions.Models;
using Attractions.Services;

namespace Attractions.Tests;

public class ServicesAndOrdersTests : IsolatedStateTestBase
{
    [Fact]
    public void OfferService_BidirectionalLinks_AndWithdrawCleansRelations()
    {
        var attractionService = new AttractionService();
        var offerService = new OfferService(attractionService);

        var attr = attractionService.AddAttraction("Wawel", "Zamek", "Kraków", maxParticipants: 30).Data!;
        var first = offerService.AddOffer(attr.Id, "Oferta A", "Opis", 50m, DateTime.Today).Data!;
        var second = offerService.AddOffer(attr.Id, "Oferta B", "Opis", 60m, DateTime.Today).Data!;

        Assert.False(offerService.LinkOffers(first.Id, first.Id).IsSuccess); // Nie można łączyć ze sobą

        var linkRes = offerService.LinkOffers(first.Id, second.Id);
        Assert.True(linkRes.IsSuccess);
        Assert.Contains(second.Id, first.RelatedOfferIds);
        Assert.Contains(first.Id, second.RelatedOfferIds);

        Assert.False(offerService.LinkOffers(first.Id, second.Id).IsSuccess); // Duplikat zablokowany

        var withdrawRes = offerService.WithdrawOffer(second.Id);
        Assert.True(withdrawRes.IsSuccess);
        Assert.Equal(OfferStatus.Withdrawn, second.Status);
        Assert.Empty(first.RelatedOfferIds);
        Assert.Empty(second.RelatedOfferIds);
    }

    [Fact]
    public void AttractionService_DeleteAttraction_CascadesOffersAddonsAndRelations()
    {
        var attractionService = new AttractionService();
        var offerService = new OfferService(attractionService);
        var addonService = new AddonService(offerService);

        var attr1 = attractionService.AddAttraction("Atrakcja 1", "Opis", "Kraków", maxParticipants: 20).Data!;
        var attr2 = attractionService.AddAttraction("Atrakcja 2", "Opis", "Wieliczka", maxParticipants: 20).Data!;

        var offer1 = offerService.AddOffer(attr1.Id, "Oferta 1", "Opis", 40m, DateTime.Today).Data!;
        var offer2 = offerService.AddOffer(attr2.Id, "Oferta 2", "Opis", 70m, DateTime.Today).Data!;
        addonService.AddAddon(offer1.Id, "Dodatek 1", "Opis", 15m);
        offerService.LinkOffers(offer1.Id, offer2.Id);

        var deleteRes = attractionService.DeleteAttraction(attr1.Id);

        Assert.True(deleteRes.IsSuccess);
        Assert.Null(attractionService.GetAttractionById(attr1.Id));
        Assert.Null(offerService.GetOfferById(offer1.Id));
        Assert.Empty(offer2.RelatedOfferIds);
    }

    [Fact]
    public void OrderService_EnforcesExactGroupOfFour_AndDailyAttractionCapacity()
    {
        var attractionService = new AttractionService();
        var offerService = new OfferService(attractionService);
        var extensionService = new OfferExtensionService(offerService);
        var orderService = new OrderService(offerService, attractionService, extensionService);

        var attr = attractionService.AddAttraction("Przystań pod Wawelem", "Rejsy", "Bulwar", maxParticipants: 6).Data!;
        var boatOffer4 = offerService.AddOffer(
            attr.Id,
            "Prywatna łódź 4-os.",
            "Tylko dla 4 osób",
            100m,
            DateTime.Today,
            minParticipants: 4,
            maxParticipants: 4).Data!;

        var standardOffer = offerService.AddOffer(
            attr.Id,
            "Spacer bulwarami",
            "Oferta standardowa",
            30m,
            DateTime.Today,
            minParticipants: 1,
            maxParticipants: 6).Data!;

        var config4 = extensionService.CreateConfiguration(boatOffer4.Id).Data!;

        // Próba zakupu dla 3 osób na ofertę ściśle 4-osobową -> odrzucona
        var failThree = orderService.PlaceOrder(
            config4,
            "Jan Kowalski",
            "jan@example.com",
            new ParticipantGroupBreakdown(adultsCount: 3));
        Assert.False(failThree.IsSuccess);

        // Zakup dla dokładnie 4 osób -> sukces (pozostają 2 miejsca pojemności dziennej atrakcji = 6 - 4)
        var okFour = orderService.PlaceOrder(
            config4,
            "Jan Kowalski",
            "jan@example.com",
            new ParticipantGroupBreakdown(adultsCount: 2, childrenCount: 2));

        Assert.True(okFour.IsSuccess);
        Assert.NotNull(okFour.Data);
        Assert.StartsWith($"WAW-{DateTime.Today:yyyy}-", okFour.Data!.OrderNumber);
        Assert.Equal(2, orderService.GetRemainingAttractionSpotsOnDate(attr, DateTime.Today));

        // Próba dokupienia 3 miejsc na inną ofertę tej samej atrakcji tego samego dnia -> przekracza limit atrakcji (6)
        var configStd = extensionService.CreateConfiguration(standardOffer.Id).Data!;
        var failCapacity = orderService.PlaceOrder(
            configStd,
            "Anna Nowak",
            "anna@example.com",
            new ParticipantGroupBreakdown(adultsCount: 3));

        Assert.False(failCapacity.IsSuccess);
    }

    [Fact]
    public void OrderService_BlocksOrderWhenParticipantProfileIsIncompatible()
    {
        var attractionService = new AttractionService();
        var offerService = new OfferService(attractionService);
        var extensionService = new OfferExtensionService(offerService);
        var orderService = new OrderService(offerService, attractionService, extensionService);

        var attr = attractionService.AddAttraction("Wieża Widokowa", "Schody", "Kraków", maxParticipants: 20).Data!;
        var offer = offerService.AddOffer(
            attr.Id,
            "Wejście na taras",
            "Brak windy",
            45m,
            DateTime.Today,
            features: new[] { new FeatureAssignment(1, "false"), new FeatureAssignment(2, "12") }).Data!;

        var config = extensionService.CreateConfiguration(offer.Id).Data!;
        var incompatibleProfile = new ParticipantProfile(
            participantAges: new[] { 35, 7 },
            requiresWheelchairAccess: true);

        var orderRes = orderService.PlaceOrder(
            config,
            "Piotr Wiśniewski",
            "piotr@example.com",
            incompatibleProfile.ToGroupBreakdown(),
            PaymentMethod.Card,
            incompatibleProfile);

        Assert.False(orderRes.IsSuccess);
        Assert.Empty(orderService.GetAllOrders());
    }

    [Fact]
    public void FeatureService_PersistsCustomFeatureToJson_AndGuardsDeletionWhenInUse()
    {
        var featureService = new FeatureService();
        var attractionService = new AttractionService();

        var addFeatureRes = featureService.AddFeature(
            "Dostępność pętli indukcyjnej",
            FeatureValueType.Boolean,
            "Wsparcie dla aparatów słuchowych",
            FeatureComparisonRule.FacilityAvailable);

        Assert.True(addFeatureRes.IsSuccess);
        int customFeatureId = addFeatureRes.Data!.Id;
        Assert.True(File.Exists(JsonFeatureStore.GetFeaturesFilePath()));

        attractionService.AddAttraction(
            "Muzeum",
            "Opis",
            "Kraków",
            features: new[] { new FeatureAssignment(customFeatureId, "true") });

        // Bez flagi kaskadowej usunięcie używanej cechy jest zablokowane
        Assert.False(featureService.DeleteFeature(customFeatureId, removeFromAssignedObjects: false).IsSuccess);

        // Z flagą kaskadową cecha zostaje odpięta i usunięta
        Assert.True(featureService.DeleteFeature(customFeatureId, removeFromAssignedObjects: true).IsSuccess);
        Assert.Null(featureService.GetFeatureById(customFeatureId));
    }

    [Fact]
    public void DataSeeder_Populates15AttractionsAnd50OffersWithGroup4Offers()
    {
        SeedFullCatalog();

        Assert.Equal(15, InMemoryData.Attractions.Count);
        Assert.Equal(50, InMemoryData.Offers.Count);

        var attractionService = new AttractionService();
        int exactFourCount = InMemoryData.Offers.Count(o =>
            o.MinParticipants == 4 &&
            o.IsExactGroupSizeOffer(attractionService.GetAttractionById(o.AttractionId)));

        Assert.True(exactFourCount >= 4);
    }
}
