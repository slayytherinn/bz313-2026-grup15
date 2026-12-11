using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Masa oturumu (table_sessions) ve garson çağrısı (waiter_calls) tablolarının kısıtları (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi masasını oluşturur.
/// </summary>
public class TableSessionConstraintsTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>, IDisposable
{
    private readonly List<IServiceScope> _scopes = [];

    // Sabit zaman (sözleşme Bölüm 1'deki örnek): 6 Aralık 2026, 16.42 UTC.
    private static readonly DateTimeOffset At = new(2026, 12, 6, 16, 42, 0, TimeSpan.Zero);

    private AppDbContext NewDb()
    {
        var scope = factory.Services.CreateScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }

    public void Dispose() => _scopes.ForEach(scope => scope.Dispose());

    // Her test kendi masa numarasını kullanır; QR anahtarı numaradan üretilir (22 karakter).
    private static DiningTable NewTable(int no) => new() { No = no, QrKey = $"test-qr-anahtari-{no:D5}" };

    private static TableSession Session(DiningTable table, DateTimeOffset? revokedAt, SessionEndReason? reason) => new()
    {
        Table = table,
        CreatedAt = At,
        ExpiresAt = At.AddHours(3),
        RevokedAt = revokedAt,
        RevokeReason = reason,
    };

    [Fact(DisplayName = "B3-TableSession · İptal zamanı dolu, nedeni boş oturum yazılamaz")]
    [Trait("Kural", "B3-TableSession"), Trait("Tur", "Entegrasyon")]
    public async Task RevokedAtWithoutReason_IsRejected()
    {
        // Verilen ve Ne zaman: iptal zamanı yazılmış ama nedeni unutulmuş oturum kaydedilince
        var db = NewDb();
        db.TableSessions.Add(Session(NewTable(31), revokedAt: At.AddHours(1), reason: null));

        // O zaman: eşleşme kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_table_sessions_revoked");
    }

    [Fact(DisplayName = "B3-TableSession · İptal nedeni dolu, zamanı boş oturum yazılamaz")]
    [Trait("Kural", "B3-TableSession"), Trait("Tur", "Entegrasyon")]
    public async Task ReasonWithoutRevokedAt_IsRejected()
    {
        // Verilen ve Ne zaman: nedeni yazılmış ama iptal zamanı unutulmuş oturum kaydedilince
        var db = NewDb();
        db.TableSessions.Add(Session(NewTable(32), revokedAt: null, reason: SessionEndReason.BillClosed));

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_table_sessions_revoked");
    }

    [Fact(DisplayName = "B3-TableSession · İptal zamanı ve nedeni birlikte dolu oturum yazılır")]
    [Trait("Kural", "B3-TableSession"), Trait("Tur", "Entegrasyon")]
    public async Task RevokedWithReason_IsAccepted()
    {
        // Verilen ve Ne zaman: adisyon kapandığı için iptal edilmiş oturum kaydedilince
        var db = NewDb();
        var session = Session(NewTable(33), revokedAt: At.AddHours(1), reason: SessionEndReason.BillClosed);
        db.TableSessions.Add(session);
        await db.SaveChangesAsync();

        // O zaman: oturum veritabanında
        Assert.True(NewDb().TableSessions.Any(s => s.Id == session.Id && s.RevokeReason == SessionEndReason.BillClosed));
    }

    [Fact(DisplayName = "B3-TableSession · Sözleşmede olmayan iptal nedeni yazılamaz")]
    [Trait("Kural", "B3-TableSession"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownReason_IsRejected()
    {
        // Verilen ve Ne zaman: nedeni sözleşmedeki dört değerden biri olmayan oturum kaydedilince
        var db = NewDb();
        db.TableSessions.Add(Session(NewTable(34), revokedAt: At.AddHours(1), reason: (SessionEndReason)99));

        // O zaman: iptal nedeni kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_table_sessions_revoke_reason");
    }

    [Fact(DisplayName = "B3-WaiterCall · Masada ikinci açık garson çağrısı yazılamaz")]
    [Trait("Kural", "B3-WaiterCall"), Trait("Tur", "Entegrasyon")]
    public async Task SecondOpenCall_IsRejected()
    {
        // Verilen: Masa 7'de açık bir çağrı
        var db = NewDb();
        var table = NewTable(7);
        db.WaiterCalls.Add(new WaiterCall { Table = table, CreatedAt = At });
        await db.SaveChangesAsync();

        // Ne zaman: aynı masadan ikinci açık çağrı kaydedilince
        db.WaiterCalls.Add(new WaiterCall { TableId = table.Id, CreatedAt = At.AddMinutes(1) });

        // O zaman: kısmi benzersiz indeks reddeder
        await ConstraintAssert.RejectedByAsync(db, "ux_waiter_calls_table_open");
    }

    [Fact(DisplayName = "B3-WaiterCall · Kapanmış çağrısı olan masada yeni açık çağrı yazılır")]
    [Trait("Kural", "B3-WaiterCall"), Trait("Tur", "Entegrasyon")]
    public async Task OpenCallAfterClosedCall_IsAccepted()
    {
        // Verilen: Masa 8'de kapanmış bir çağrı
        var db = NewDb();
        var table = NewTable(8);
        db.WaiterCalls.Add(new WaiterCall
        {
            Table = table, Status = WaiterCallStatus.Closed, CreatedAt = At, ClosedAt = At.AddMinutes(2),
        });
        await db.SaveChangesAsync();

        // Ne zaman: aynı masadan yeni açık çağrı kaydedilince
        db.WaiterCalls.Add(new WaiterCall { TableId = table.Id, CreatedAt = At.AddMinutes(10) });
        await db.SaveChangesAsync();

        // O zaman: masanın iki çağrısı var (biri kapalı, biri açık)
        Assert.Equal(2, NewDb().WaiterCalls.Count(c => c.TableId == table.Id));
    }

    [Fact(DisplayName = "B3-WaiterCall · Kapanış zamanı boş kapanmış çağrı yazılamaz")]
    [Trait("Kural", "B3-WaiterCall"), Trait("Tur", "Entegrasyon")]
    public async Task ClosedCallWithoutClosedAt_IsRejected()
    {
        // Verilen ve Ne zaman: durumu Closed ama kapanış zamanı boş çağrı kaydedilince
        var db = NewDb();
        db.WaiterCalls.Add(new WaiterCall { Table = NewTable(9), Status = WaiterCallStatus.Closed, CreatedAt = At });

        // O zaman: eşleşme kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_waiter_calls_status_closed_at");
    }
}