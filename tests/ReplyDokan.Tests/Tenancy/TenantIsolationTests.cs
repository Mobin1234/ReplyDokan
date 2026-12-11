using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Common;
using ReplyDokan.Core.Tenants;
using ReplyDokan.Infrastructure.Persistence;

namespace ReplyDokan.Tests.Tenancy;

/// <summary>Task 1.3: Tenant A kokhono Tenant B-r data pabe na.</summary>
public class TenantIsolationTests
{
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();

    [Fact]
    public async Task Each_tenant_sees_only_its_own_rows()
    {
        var db = Guid.NewGuid().ToString();

        await using (var a = TestDbContext.Create(db, TenantA))
        {
            a.Notes.Add(new TestNote { Text = "A-r product" });
            await a.SaveChangesAsync();
        }
        await using (var b = TestDbContext.Create(db, TenantB))
        {
            b.Notes.Add(new TestNote { Text = "B-r product" });
            await b.SaveChangesAsync();
        }

        await using var asA = TestDbContext.Create(db, TenantA);
        var seenByA = await asA.Notes.Select(n => n.Text).ToListAsync();

        Assert.Equal(["A-r product"], seenByA);
    }

    [Fact]
    public async Task TenantId_is_stamped_automatically_on_insert()
    {
        await using var ctx = TestDbContext.Create(Guid.NewGuid().ToString(), TenantA);
        var note = new TestNote { Text = "x" };
        ctx.Notes.Add(note);
        await ctx.SaveChangesAsync();

        Assert.Equal(TenantA, note.TenantId);
    }

    [Fact]
    public async Task No_tenant_means_no_rows()
    {
        var db = Guid.NewGuid().ToString();
        await using (var a = TestDbContext.Create(db, TenantA))
        {
            a.Notes.Add(new TestNote { Text = "A" });
            await a.SaveChangesAsync();
        }

        await using var anonymous = TestDbContext.Create(db, tenantId: null);
        Assert.Empty(await anonymous.Notes.ToListAsync());
    }

    [Fact]
    public async Task Cannot_insert_row_for_another_tenant()
    {
        await using var ctx = TestDbContext.Create(Guid.NewGuid().ToString(), TenantA);
        ctx.Notes.Add(new TestNote { Text = "chalaki", TenantId = TenantB });

        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task Admin_can_bypass_tenant_filter_explicitly()
    {
        var db = Guid.NewGuid().ToString();
        await using (var a = TestDbContext.Create(db, TenantA)) { a.Notes.Add(new TestNote { Text = "A" }); await a.SaveChangesAsync(); }
        await using (var b = TestDbContext.Create(db, TenantB)) { b.Notes.Add(new TestNote { Text = "B" }); await b.SaveChangesAsync(); }

        await using var admin = TestDbContext.Create(db, tenantId: null);
        var all = await admin.Notes.IgnoreQueryFilters([AppDbContext.TenantFilter]).CountAsync();

        Assert.Equal(2, all);
    }
}

public class TestNote : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }
    public string Text { get; set; } = "";
}

/// <summary>AppDbContext + ekta test-only tenant-owned entity. Asol filter logic-i test hoy.</summary>
public class TestDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : AppDbContext(options, tenant)
{
    public DbSet<TestNote> Notes => Set<TestNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestNote>();
        base.OnModelCreating(modelBuilder);
    }

    public static TestDbContext Create(string databaseName, Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        return new TestDbContext(options, new FixedTenantContext(tenantId));
    }
}

public sealed class FixedTenantContext(Guid? tenantId) : ITenantContext
{
    public Guid? TenantId => tenantId;
}
