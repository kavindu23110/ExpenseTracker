using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Tests;

public class SimilarShopsTests
{
    [Theory]
    [InlineData("Keells", "keels")]
    [InlineData("Keells", "KEELLS")]
    [InlineData("Keells", "Keells Super - Kandy")]
    [InlineData("p & S", "P n S")]
    [InlineData("p & S", "p&s")]
    [InlineData("Perera Stores", "Perera (Pvt) Ltd")]
    [InlineData("Karunarathna Stores", "Karunaratne")]
    [InlineData("Food City", "Foodcity")]
    public void Similar(string a, string b)
    {
        Assert.True(SimilarShops.AreSimilar(a, b));
        Assert.True(SimilarShops.AreSimilar(b, a));
    }

    [Theory]
    [InlineData("Rice", "Rich Super")]
    [InlineData("Meat shop", "shop")]
    [InlineData("Silva Stores", "Perera Stores")]
    [InlineData("Lanka Agri", "Kandy Agri")]
    [InlineData("Keells Kandy", "Keells Colombo")]
    [InlineData("Kandy", "Nawaloka Kandy")]
    public void Not_similar(string a, string b)
    {
        Assert.False(SimilarShops.AreSimilar(a, b));
        Assert.False(SimilarShops.AreSimilar(b, a));
    }

    [Fact]
    public void Groups_similar_names_with_the_most_used_first()
    {
        var group = Assert.Single(SimilarShops.Find(["keels", "Rice", "Keells Kandy", "Keells", "Keells"], []));

        Assert.Equal(["Keells", "Keells Kandy", "keels"], group);
    }

    [Fact]
    public void Names_said_to_be_different_never_share_a_group()
    {
        ShopDifference[] differences = [new("Keells", "KEELLS KANDY")];

        Assert.Empty(SimilarShops.Find(["Keells", "Keells Kandy"], differences));
        Assert.DoesNotContain(SimilarShops.Find(["Keells", "Keells Kandy", "keels"], differences), g => g.Contains("Keells") && g.Contains("Keells Kandy"));
    }
}
