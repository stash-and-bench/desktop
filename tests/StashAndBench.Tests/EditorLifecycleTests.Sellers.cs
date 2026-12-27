using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    [Fact]
    public async Task SellerChoices_SortActiveAndInactiveNamesSeparatelyAcrossLookupsFiltersAndEditors()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var assigned = new Seller { Name = "eBay", IsActive = false };
        using (var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.Sellers.AddRange(
                assigned,
                new Seller { Name = "HobbyLink" },
                new Seller { Name = "atlas", IsActive = false },
                new Seller { Name = "amazon" });
            db.ModelKits.Single().Seller = assigned;
            db.Tools.Single().Seller = assigned;
            db.Consumables.Single().Seller = assigned;
            db.SaveChanges();
        }

        _ = services.GetRequiredService<NavigationViewModel>();
        var lookups = services.GetRequiredService<LookupsViewModel>();
        lookups.SelectedLookupType = lookups.LookupTypes.Single(type => type.LookupType == LookupType.Seller);
        await lookups.InitializeAsync();
        var kits = services.GetRequiredService<KitsListViewModel>();
        await kits.InitializeAsync();
        var kit = (KitEditViewModel)await fixture.LoadAsync("Kit");
        var tool = (ToolEditViewModel)await fixture.LoadAsync("Tool");
        var consumable = (ConsumableEditViewModel)await fixture.LoadAsync("Consumable");
        kits.SelectedSellerFilter = kits.Sellers.Single(seller => seller.Id == assigned.Id);

        AssertLists(["amazon", "HobbyLink", "atlas", "eBay"], ["amazon", "HobbyLink", "eBay"]);
        lookups.SearchText = "A";
        Assert.Equal(["amazon", "atlas", "eBay"], lookups.LookupValues.Select(row => row.Name));
        lookups.ShowInactive = false;
        Assert.Equal("amazon", Assert.Single(lookups.LookupValues).Name);
        lookups.SearchText = null;
        lookups.ShowInactive = true;

        fixture.Dialogs.Confirm = true;
        lookups.SelectedLookupValue = lookups.LookupValues.Single(row => row.Id == assigned.Id);
        await lookups.ReactivateSelectedCommand.ExecuteAsync(null);
        AssertLists(["amazon", "eBay", "HobbyLink", "atlas"], ["amazon", "eBay", "HobbyLink"]);
        lookups.EditName = "Acme";
        await lookups.SaveSelectedCommand.ExecuteAsync(null);
        AssertLists(["Acme", "amazon", "HobbyLink", "atlas"], ["Acme", "amazon", "HobbyLink"]);
        await lookups.DeactivateSelectedCommand.ExecuteAsync(null);
        AssertLists(["amazon", "HobbyLink", "Acme", "atlas"], ["amazon", "HobbyLink", "Acme"]);
        Assert.Empty(fixture.Dialogs.Errors);

        void AssertLists(string[] all, string[] editable)
        {
            Assert.Equal(all, lookups.LookupValues.Select(row => row.Name));
            Assert.Equal(all, kits.Sellers.Select(seller => seller.Name));
            Assert.Equal(editable, kit.Sellers.Select(seller => seller.Name));
            Assert.Equal(editable, tool.Sellers.Select(seller => seller.Name));
            Assert.Equal(editable, consumable.Sellers.Select(seller => seller.Name));
            Assert.Equal(assigned.Id, kits.SelectedSellerFilter?.Id);
            Assert.Equal(assigned.Id, kit.SelectedSeller?.Id);
            Assert.Equal(assigned.Id, tool.SelectedSeller?.Id);
            Assert.Equal(assigned.Id, consumable.SelectedSeller?.Id);
        }
    }

    [Fact]
    public async Task Kits_SortBySellerKeepsInactiveNamesInAlphabeticalOrderInBothDirections()
    {
        using var fixture = new Fixture();
        using (var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.ModelKits.AddRange(
                new ModelKit { Name = "A", Seller = new Seller { Name = "HobbyLink" } },
                new ModelKit { Name = "B", Seller = new Seller { Name = "eBay", IsActive = false } },
                new ModelKit { Name = "C", Seller = new Seller { Name = "Amazon" } });
            db.SaveChanges();
        }

        var kits = fixture.Services.GetRequiredService<KitsListViewModel>();
        await kits.InitializeAsync();
        kits.SelectedSortOption = kits.SortOptions.Single(option => option.Field == ModelKitSortField.Seller);
        await kits.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(["-", "Amazon", "eBay", "HobbyLink"], kits.Kits.Select(kit => kit.Seller));

        kits.SortByCommand.Execute(ModelKitSortField.Seller);
        await kits.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(["HobbyLink", "eBay", "Amazon", "-"], kits.Kits.Select(kit => kit.Seller));
    }
}
