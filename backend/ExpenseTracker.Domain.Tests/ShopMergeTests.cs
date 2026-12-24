using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Tests;

public class ShopMergeTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);

    private static Bill BillFrom(string shop) =>
        Bill.Create(new BillContent(BillLanguage.English, shop, null, null, null, null, Day, null, null, null, null, [new BillItem("Tea", 1, 5)], []), shop, Day, 5, BillCategory.Other, false, null);

    [Fact]
    public void A_merged_bill_gets_its_first_shop_name_back()
    {
        var bill = BillFrom("Keells Kandy");

        bill.MergeShop("Keells");
        bill.MergeShop("Keells Super");
        Assert.Equal(("Keells Super", "Keells Kandy"), (bill.Merchant, bill.OriginalMerchant));

        bill.SeparateShop("Keells Kandy");
        Assert.Equal(("Keells Kandy", null), (bill.Merchant, bill.OriginalMerchant));
    }

    [Fact]
    public void Merging_into_its_own_name_changes_nothing()
    {
        var bill = BillFrom("Keells");

        bill.MergeShop("Keells");
        bill.SeparateShop("Other");

        Assert.Equal(("Keells", null), (bill.Merchant, bill.OriginalMerchant));
    }

    [Fact]
    public void Editing_keeps_the_original_name_unless_the_shop_changes()
    {
        var bill = BillFrom("Keells Kandy");
        bill.MergeShop("Keells");

        bill.Edit("Keells", Day, 6, [new BillItem("Tea", 1, 6)]);
        Assert.Equal("Keells Kandy", bill.OriginalMerchant);

        bill.Edit("Cargills", Day, 6, [new BillItem("Tea", 1, 6)]);
        Assert.Null(bill.OriginalMerchant);
    }

    [Fact]
    public void Resolves_merged_names_whatever_their_capitals()
    {
        ShopAlias[] aliases = [new("Keells Kandy", "Keells")];

        Assert.Equal("Keells", ShopAlias.Resolve(aliases, " KEELLS kandy "));
        Assert.Equal("Cargills", ShopAlias.Resolve(aliases, "Cargills"));
        Assert.Throws<DomainException>(() => new ShopAlias("Keells", "Keells"));
    }

    [Fact]
    public void A_shop_typed_with_other_capitals_is_the_saved_one()
    {
        string[] shops = ["Cargills food city", "KEELLS", "Keells"];
        Assert.Equal("Cargills food city", ShopAlias.SavedSpelling(shops, "Cargills Food City "));
        Assert.Equal("Keells", ShopAlias.SavedSpelling(shops, "Keells"));
        Assert.Equal("New Shop", ShopAlias.SavedSpelling(shops, "New Shop"));
    }
}
