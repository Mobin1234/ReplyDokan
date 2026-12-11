using Microsoft.EntityFrameworkCore;
using ReplyDokan.Core.Webhooks;

namespace ReplyDokan.Tests.Infrastructure;

/// <summary>Docker lage. Docker chara: dotnet test --filter "Category!=Integration"</summary>
[Collection(SqlServerCollection.Name)]
[Trait("Category", "Integration")]
public class WebhookEventPersistenceTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task WebhookEvent_is_saved_and_read_back_with_json_payload()
    {
        const string payload = """{"object":"page","entry":[{"id":"123","messaging":[{"message":{"mid":"m_1","text":"kurti er dam koto?"}}]}]}""";

        long id;
        await using (var db = fixture.CreateDbContext())
        {
            var evt = new WebhookEvent { Source = "meta", Payload = payload };
            db.WebhookEvents.Add(evt);
            await db.SaveChangesAsync();
            id = evt.Id;
        }

        await using (var db = fixture.CreateDbContext())
        {
            var loaded = await db.WebhookEvents.SingleAsync(x => x.Id == id);

            Assert.Equal("meta", loaded.Source);
            Assert.Null(loaded.ProcessedAt);
            Assert.Contains("kurti er dam koto?", loaded.Payload);
        }
    }

    [Fact]
    public async Task Payload_column_rejects_invalid_json()
    {
        // ISJSON check constraint invalid JSON reject kore.
        await using var db = fixture.CreateDbContext();
        db.WebhookEvents.Add(new WebhookEvent { Payload = "eta json na" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
