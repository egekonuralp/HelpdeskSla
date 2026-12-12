using HelpdeskSla.Application.Common;
using HelpdeskSla.Application.Exceptions;
using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using HelpdeskSla.Domain.Tests.Fakes;
using HelpdeskSla.Infrastructure.Persistence;
using HelpdeskSla.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace HelpdeskSla.Domain.Tests.Repositories;

public class EfTicketRepositoryTests
{
    [Fact]
    public void Add_ValidTicket_SavesTicketToDatabase()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);

        var ticket = new Ticket(
            "Test Ticket",
            "Repository test açıklaması",
            TicketPriority.High);

        // Act
        repository.Add(ticket);

        // Assert       
        Assert.Equal(1, context.Tickets.Count());

        var savedTicket = context.Tickets.First();
        Assert.Equal("Test Ticket", savedTicket.Title);
    }

    [Fact]
    public void Add_NullTicket_ThrowsArgumentNullException()
    {
        // Arrange 
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);

        // Act
        var exception = Assert.Throws<ArgumentNullException>(() =>
            repository.Add(null!));

        // Assert
        Assert.Equal("ticket", exception.ParamName);
        Assert.Empty(context.Tickets);
    }

    [Fact]
    public void Add_ValidTicket_CanBeReadFromAnotherContext()
    {
        // Arrange
        var databaseName = Guid.NewGuid().ToString();

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        var ticket = new Ticket(
            "Persistent Ticket",
            "İkinci context üzerinden okunacak.",
            TicketPriority.Critical);

        // Act 
        using (var writeContext = new HelpdeskDbContext(options))
        {
            var repository = new EfTicketRepository(writeContext);

            repository.Add(ticket);
        }
        
        // Assert
        using (var readContext = new HelpdeskDbContext(options))
        {
            var savedTicket = readContext.Tickets
                .AsNoTracking()
                .FirstOrDefault();

            Assert.NotNull(savedTicket);
            Assert.Equal("Persistent Ticket", savedTicket.Title);
            Assert.Equal(TicketPriority.Critical, savedTicket.Priority);
        }
    }

    [Fact]
    public async Task GetByIdAsync_ExistingTicket_ReturnsTicket()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        var ticket = new Ticket(
            "Async Test",
            "Asenkron Ticket sorgulama",
            TicketPriority.High);

        await repo.AddAsync(ticket);
        await context.SaveChangesAsync();

        // Act
        var savedTicket = await repo.GetByIdAsync(ticket.Id);

        // Assert
        Assert.NotNull(savedTicket);
        Assert.Equal("Async Test", savedTicket.Title);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistingTicket_ReturnsNull()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        // Act
        var savedTicket = await repo.GetByIdAsync(999);

        // Assert
        Assert.Null(savedTicket);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetByIdAsync_InvalidId_ThrowsArgumentOutOfRangeException(int id)
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => 
            repo.GetByIdAsync(id));

        Assert.Equal("id", exception.ParamName);
    }

    [Fact]
    public async Task GetByIdAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        
        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => 
            repo.GetByIdAsync(1, cts.Token));
    }

    [Fact]
    public async Task GetAllAsync_WithTwoTickets_ReturnsBothTickets()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        var ticket1 = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor.",
            TicketPriority.Low);

        var ticket2 = new Ticket(
            "İnternet Sorunu",
            "İnternet bağlantısı kesiliyor.",
            TicketPriority.High);

        repo.Add(ticket1);
        repo.Add(ticket2);

        // Act 
        var tickets = await repo.GetAllAsync();

        // Assert
        Assert.NotNull(tickets);
        Assert.Equal(2, tickets.Count);
        Assert.Contains(tickets, t => t.Title == "Yazıcı Arızası");
        Assert.Contains(tickets, t => t.Title == "İnternet Sorunu");
    }

    [Fact]
    public async Task GetAllAsync_EmptyDatabase_ReturnsEmptyList()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        // Act
        var tickets = await repo.GetAllAsync();

        // Assert
        Assert.Empty(tickets);
    }

    [Fact]
    public async Task GetAllAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repo.GetAllAsync(cts.Token));
    }

    [Fact]
    public async Task AddAsync_ValidTicket_TracksTicketWithoutSaving()
    {
        // Arrange
        var databaseName = Guid.NewGuid().ToString();

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);

        var ticket = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor.",
            TicketPriority.Low);

        // Act
        await repository.AddAsync(ticket);
        var entry = context.Entry(ticket);
        Assert.Equal(EntityState.Added, entry.State);

        // Assert
        using var verificationContext = new HelpdeskDbContext(options);

        var savedTickets = await verificationContext.Tickets
            .AsNoTracking()
            .ToListAsync();

        Assert.Empty(savedTickets);
    }

    [Fact]
    public async Task AddAsync_NullTicket_ThrowsArgumentNullException()
    {
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            repo.AddAsync(null!));

        Assert.Equal("ticket", exception.ParamName);
    }

    [Fact]
    public async Task AddAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange 
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repo = new EfTicketRepository(context);

        var ticket = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor.",
            TicketPriority.Low);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repo.AddAsync(ticket, cts.Token));

        using var verificationContext = new HelpdeskDbContext(options);

        var savedTickets = await verificationContext.Tickets
            .AsNoTracking()
            .ToListAsync();

        Assert.Empty(savedTickets);
    }

    [Fact]
    public async Task Tracking_ChangedTicketTitle_SavesChangesToDatabase()
    {
        // Arrange 
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);

        var ticket = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor.",
            TicketPriority.Low);

        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();

        // Act
        var trackedTicket = await context.Tickets
            .FirstAsync(t => t.Id == ticket.Id);

        trackedTicket.UpdateTitle("Yeni Başlık");
        await context.SaveChangesAsync();

        // Assert
        using var newContext = new HelpdeskDbContext(options);

        var savedTicket = await newContext.Tickets
            .AsNoTracking()
            .FirstAsync(t => t.Id == ticket.Id);

        Assert.Equal("Yeni Başlık", trackedTicket.Title);
    }

    [Fact]
    public async Task AsNoTracking_ChangedTicketTitle_DoesNotSaveChangesToDatabase()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);

        var ticket = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor",
            TicketPriority.Medium);

        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();

        using var newContext = new HelpdeskDbContext(options);

        var detachedTicket = await newContext.Tickets
            .AsNoTracking()
            .FirstAsync(t => t.Id == ticket.Id);

        // Act
        detachedTicket.UpdateTitle("Yeni Başlık");
        await newContext.SaveChangesAsync();

        // Assert
        using var extraContext = new HelpdeskDbContext(options);

        var savedTicket = await extraContext.Tickets
            .AsNoTracking()
            .FirstAsync(t => t.Id == ticket.Id);

        Assert.Equal("Yazıcı Arızası", savedTicket.Title);
    }

    [Fact]
    public async Task ChangeTracker_TracksEntityStatesCorrectly()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);

        var ticket = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor",
            TicketPriority.Medium);

        // Act
        context.Tickets.Add(ticket);
        var state = context.Entry(ticket).State;

        await context.SaveChangesAsync();
        var stateAfterSave = context.Entry(ticket).State;

        ticket.UpdateTitle("Yeni Başlık");
        context.ChangeTracker.DetectChanges();
        var stateAfterUpdate = context.Entry(ticket).State;

        // Assert
        Assert.Equal(EntityState.Added, state);
        Assert.Equal(EntityState.Unchanged, stateAfterSave);
        Assert.Equal(EntityState.Modified, stateAfterUpdate);
    }

    [Fact]
    public async Task AsNoTracking_ReturnsDetachedEntity()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);

        var ticket = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor",
            TicketPriority.Medium);

        context.Tickets.Add(ticket);
        await context.SaveChangesAsync();

        using var newContext = new HelpdeskDbContext(options);

        var ticket2 = await newContext.Tickets
            .AsNoTracking()
            .FirstAsync(t => t.Id == ticket.Id);

        var state = newContext.Entry(ticket2).State;

        // Assert
        Assert.Equal(EntityState.Detached, state);
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ConcurrentUpdates_SecondSave_ThrowsConcurrencyException()
    {
        var databaseName = $"HelpdeskSlaConcurrencyTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Concurrency Testi",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();
            }

            await using var contextA = new HelpdeskDbContext(options);
            await using var contextB = new HelpdeskDbContext(options);

            var ticketA = await contextA.Tickets.SingleAsync();
            var ticketB = await contextB.Tickets.SingleAsync();

            ticketA.UpdateTitle("Personel A Güncelledi");
            await contextA.SaveChangesAsync();

            ticketB.UpdateTitle("Personel B Güncelledi");

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                contextB.SaveChangesAsync());

            await using var verificationContext = new HelpdeskDbContext(options);

            var savedTicket = await verificationContext.Tickets
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("Personel A Güncelledi", savedTicket.Title);
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task SaveChangesAsync_ConcurrencyConflict_ThrowsTicketConcurrencyException()
    {
        // Arrange
        var databaseName = $"HelpdeskSlaConcurrencyTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Concurrency Testi",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();
            }

            await using var contextA = new HelpdeskDbContext(options);
            await using var contextB = new HelpdeskDbContext(options);

            var ticketA = await contextA.Tickets.SingleAsync();
            var ticketB = await contextB.Tickets.SingleAsync();

            ticketA.UpdateTitle("Personel A Güncelledi");
            await contextA.SaveChangesAsync();

            ticketB.UpdateTitle("Personel B Güncelledi");
            var repositoryB = new EfTicketRepository(contextB);

            // Act & Assert
            var exception = await Assert.ThrowsAsync<TicketConcurrencyException>(() =>
                repositoryB.SaveChangesAsync());

            Assert.IsType<DbUpdateConcurrencyException>(exception.InnerException);

            await using var verificationContext = new HelpdeskDbContext(options);

            var savedTicket = await verificationContext.Tickets
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("Personel A Güncelledi", savedTicket.Title);
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task UpdateTicketTitleAsync_StaleRowVersion_ThrowsTicketConcurrencyException()
    {
        // Arrange
        var databaseName = $"HelpdeskSlaConcurrencyTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        int ticketId;

        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Concurrency Testi",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();

                ticketId = ticket.Id;
            }

            byte[] oldRowVersion;

            await using (var readContext = new HelpdeskDbContext(options))
            {
                var ticket = await readContext.Tickets.SingleAsync();

                oldRowVersion = ticket.RowVersion.ToArray();
            }

            await using (var otherContext = new HelpdeskDbContext(options))
            {
                var ticket = await otherContext.Tickets.SingleAsync();

                ticket.UpdateTitle("Personel B Güncelledi");

                await otherContext.SaveChangesAsync();
            }

            await using (var updateContext = new HelpdeskDbContext(options))
            {
                var repository = new EfTicketRepository(updateContext);
                var unitOfWork = new EfUnitOfWork(updateContext);

                var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

                await Assert.ThrowsAsync<TicketConcurrencyException>(() =>
                    service.UpdateTicketTitleAsync(ticketId, "Personel A Güncelledi", oldRowVersion));
            }

            await using (var verificationContext = new HelpdeskDbContext(options))
            {
                var savedTicket = await verificationContext.Tickets
                    .AsNoTracking()
                    .SingleAsync();

                Assert.Equal("Personel B Güncelledi", savedTicket.Title);
            }
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task UpdateTicketTitleAsync_ValidRowVersion_UpdatesTicketAndCreatesAuditLog()
    {
        // Arrange
        var databaseName = $"HelpdeskSlaConcurrencyTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        int ticketId;
        byte[] oldRowVersion;

        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Test Amaçlı Test",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();

                ticketId = ticket.Id;
                oldRowVersion = ticket.RowVersion.ToArray();
            }

            // Act
            await using (var updateContext = new HelpdeskDbContext(options))
            {
                var repository = new EfTicketRepository(updateContext);
                var unitOfWork = new EfUnitOfWork(updateContext);

                var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

                await service.UpdateTicketTitleAsync(ticketId, "Yeni Başlık", oldRowVersion);
            }

            // Assert
            await using (var verificationContext = new HelpdeskDbContext(options))
            {
                var savedTicket = await verificationContext.Tickets
                    .AsNoTracking()
                    .SingleAsync(x => x.Id == ticketId);

                var savedAuditLog = await verificationContext.TicketAuditLogs
                    .AsNoTracking()
                    .SingleAsync();

                Assert.Equal("Yeni Başlık", savedTicket.Title);
                Assert.Equal(ticketId, savedAuditLog.TicketId);
                Assert.Equal("Eski Başlık", savedAuditLog.OldTitle);
                Assert.Equal("Yeni Başlık", savedAuditLog.NewTitle);
            }
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task SaveChangesAsync_InvalidAuditLogForeignKey_RollsBackTicketUpdate()
    {
        // Arrange
        var databaseName = $"HelpdeskSlaTransactionTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        int ticketId;

        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Test Amaçlı Test",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();

                ticketId = ticket.Id;
            }

            // Act
            await using (var updateContext =  new HelpdeskDbContext(options))
            {
                var ticket = await updateContext.Tickets
                    .SingleAsync(x => x.Id == ticketId);

                ticket.UpdateTitle("Yeni Başlık");

                var invalidAuditLog = new TicketAuditLog(int.MaxValue, "Eski Başlık", "Yeni Başlık");

                updateContext.TicketAuditLogs.Add(invalidAuditLog);

                await Assert.ThrowsAsync<DbUpdateException>(() =>
                    updateContext.SaveChangesAsync());
            }

            // Assert
            await using (var verificationContext = new HelpdeskDbContext(options))
            {
                var savedTicket = await verificationContext.Tickets
                    .AsNoTracking()
                    .SingleAsync(x => x.Id == ticketId);

                var auditLogCount = await verificationContext.TicketAuditLogs
                    .CountAsync();

                Assert.Equal("Eski Başlık", savedTicket.Title);
                Assert.Equal(0, auditLogCount);
            }
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ExplicitTransaction_SecondSaveFails_RollsBackFirstSave()
    {
        // Arrange
        var databaseName = $"HelpdeskSlaTransactionTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        int ticketId;
        
        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Test Amaçlı Test",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();

                ticketId = ticket.Id;
            }

            // Act
            await using (var updateContext = new HelpdeskDbContext(options))
            {
                var ticket = await updateContext.Tickets
                    .SingleAsync(x => x.Id == ticketId);

                await using var transaction = await updateContext.Database.BeginTransactionAsync();

                try
                {
                    ticket.UpdateTitle("Yeni Başlık");
                    await updateContext.SaveChangesAsync();

                    var invalidAuditLog = new TicketAuditLog(int.MaxValue, "Eski Başlık", "Yeni Başlık");

                    updateContext.TicketAuditLogs.Add(invalidAuditLog);

                    await Assert.ThrowsAsync<DbUpdateException>(() =>
                        updateContext.SaveChangesAsync());
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            // Assert
            await using (var verificationContext = new HelpdeskDbContext(options))
            {
                var savedTicket = await verificationContext.Tickets
                    .AsNoTracking()
                    .SingleAsync(x => x.Id == ticketId);

                var auditLogCount = await verificationContext.TicketAuditLogs
                    .CountAsync();

                Assert.Equal("Eski Başlık", savedTicket.Title);
                Assert.Equal(0, auditLogCount);
            }
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ExplicitTransaction_BothSavesSucceed_CommitsAllChanges()
    {
        // Arrange
        var databaseName = $"HelpdeskSlaTransactionTest_{Guid.NewGuid():N}";
        var connectionString = $@"Server=(localdb)\MSSQLLocalDB;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        int ticketId;

        try
        {
            await using (var setupContext = new HelpdeskDbContext(options))
            {
                await setupContext.Database.EnsureCreatedAsync();

                var ticket = new Ticket(
                    "Eski Başlık",
                    "Test Amaçlı Test",
                    TicketPriority.High);

                setupContext.Tickets.Add(ticket);
                await setupContext.SaveChangesAsync();

                ticketId = ticket.Id;
            }

            // Act
            await using (var updateContext = new HelpdeskDbContext(options))
            {
                var ticket = await updateContext.Tickets
                    .SingleAsync(x => x.Id == ticketId);

                await using var transaction = await updateContext.Database.BeginTransactionAsync();

                try
                {
                    ticket.UpdateTitle("Yeni Başlık");
                    await updateContext.SaveChangesAsync();

                    var newAuditLog = new TicketAuditLog(ticketId, "Eski Başlık", "Yeni Başlık");

                    updateContext.TicketAuditLogs.Add(newAuditLog);
                    await updateContext.SaveChangesAsync();

                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }

            // Assert
            await using (var verificationContext = new HelpdeskDbContext(options))
            {
                var savedTicket = await verificationContext.Tickets
                    .AsNoTracking()
                    .SingleAsync(x => x.Id == ticketId);

                var savedAuditLog = await verificationContext.TicketAuditLogs
                    .AsNoTracking()
                    .SingleAsync();

                var savedAuditLogCount = await verificationContext.TicketAuditLogs
                    .CountAsync();

                Assert.Equal("Yeni Başlık", savedTicket.Title);
                Assert.Equal(1, savedAuditLogCount);
                Assert.Equal(ticketId, savedAuditLog.TicketId);
                Assert.Equal("Eski Başlık", savedAuditLog.OldTitle);
                Assert.Equal("Yeni Başlık", savedAuditLog.NewTitle);
            }
        }
        finally
        {
            await using var cleanupContext = new HelpdeskDbContext(options);
            await cleanupContext.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task AddAsync_UnitOfWorkSaves_PersistsTicket()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var dbContext = new HelpdeskDbContext(options);   
        
        // Act
        var repository = new EfTicketRepository(dbContext);
        var unitOfWork = new EfUnitOfWork(dbContext);

        var ticket = new Ticket(
            "Eski Başlık",
            "Test Amaçlı Test",
            TicketPriority.High);

        await repository.AddAsync(ticket);
        await unitOfWork.SaveChangesAsync();

        // Assert
        await using var verificationContext = new HelpdeskDbContext(options);
        
        var savedTicket = await verificationContext.Tickets
            .AsNoTracking()
            .SingleAsync(t => t.Id == ticket.Id);

        Assert.Equal(ticket.Id, savedTicket.Id);
        Assert.Equal("Eski Başlık", savedTicket.Title);
        Assert.Equal("Test Amaçlı Test", savedTicket.Description);
        Assert.Equal(TicketPriority.High, savedTicket.Priority);
    }

    [Fact]
    public async Task GetPagedAsync_StatusAndPriorityFilter_ReturnsMatchingTickets()
    {
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using (var context = new HelpdeskDbContext(options))
        {
            var ticket1 = new Ticket(
                "Network Issue",
                "Network connection failed",
                TicketPriority.Critical);

            var ticket2 = new Ticket(
                "Printer Issue",
                "Printer is not responding",
                TicketPriority.Medium);

            var ticket3 = new Ticket(
                "Database Error",
                "Database connection failed",
                TicketPriority.Critical);

            ticket3.Assign(5);
            ticket3.StartProgress();

            var ticket4 = new Ticket(
                "Database Error",
                "Database connection failed",
                TicketPriority.Critical);

            context.Tickets.Add(ticket1);
            context.Tickets.Add(ticket2);
            context.Tickets.Add(ticket3);
            context.Tickets.Add(ticket4);
            await context.SaveChangesAsync();
        }

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            Status = TicketStatus.Open,
            Priority = TicketPriority.Critical
        };

        using (var verificationContext = new HelpdeskDbContext(options))
        {
            var repository = new EfTicketRepository(verificationContext);
            var result = await repository.GetPagedAsync(parameters);

            Assert.Equal(2, result.TotalCount);
            Assert.Equal(2, result.Items.Count);
            Assert.Equal(1, result.TotalPages);
            Assert.All(result.Items, ticket =>
            {
                Assert.Equal(TicketStatus.Open, ticket.Status);
                Assert.Equal(TicketPriority.Critical, ticket.Priority);
            });
            Assert.Contains(result.Items, t => t.Title == "Network Issue");
            Assert.DoesNotContain(result.Items, t => t.Title == "Printer Issue");
        }
    }

    [Fact]
    public async Task GetPagedAsync_SortByIdDescending_ReturnsCorrectOrder()
    {
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using (var context = new HelpdeskDbContext(options))
        {
            var ticket1 = new Ticket(
                "Network Issue",
                "Network connection failed",
                TicketPriority.Critical);

            var ticket2 = new Ticket(
                "Printer Issue",
                "Printer is not responding",
                TicketPriority.Medium);

            var ticket3 = new Ticket(
                "Database Error",
                "Database connection failed",
                TicketPriority.Critical);

            context.Tickets.Add(ticket1);
            context.Tickets.Add(ticket2);
            context.Tickets.Add(ticket3);
            await context.SaveChangesAsync();
        }

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            SortBy = "id",
            SortDirection = "desc"
        };

        using (var verificationContext = new HelpdeskDbContext(options))
        {
            var repository = new EfTicketRepository(verificationContext);
            var result = await repository.GetPagedAsync(parameters);

            Assert.Equal("Database Error", result.Items[0].Title);
            Assert.Equal("Printer Issue", result.Items[1].Title);
            Assert.Equal("Network Issue", result.Items[2].Title);
            Assert.Equal(3, result.TotalCount);
            Assert.Equal(3, result.Items.Count);
        }
    }

    [Fact]
    public async Task GetPagedAsync_SortByCreatedAtDescending_ReturnsNewestFirst()
    {
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var startTime = new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero);
        var timeProvider = new FakeTimeProvider(startTime);

        using (var context = new HelpdeskDbContext(options))
        {
            var ticket1 = new Ticket(
                "Network Issue",
                "Network connection failed",
                TicketPriority.Critical,
                timeProvider);

            timeProvider.Advance(TimeSpan.FromHours(1));

            var ticket2 = new Ticket(
                "Database Error",
                "Database connection failed",
                TicketPriority.Critical,
                timeProvider);

            timeProvider.Advance(TimeSpan.FromHours(1));

            var ticket3 = new Ticket(
                "Printer Issue",
                "Printer is not responding",
                TicketPriority.Medium,
                timeProvider);

            context.Tickets.AddRange(ticket1, ticket3, ticket2);
            await context.SaveChangesAsync();
        }

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            SortBy = "createdAt",
            SortDirection = "desc"
        };

        using (var verificationContext = new HelpdeskDbContext(options))
        {
            var repository = new EfTicketRepository(verificationContext);
            var result = await repository.GetPagedAsync(parameters);

            Assert.Equal(3, result.TotalCount);
            Assert.Equal(3, result.Items.Count);

            Assert.Equal("Printer Issue", result.Items[0].Title);
            Assert.Equal("Database Error", result.Items[1].Title);
            Assert.Equal("Network Issue", result.Items[2].Title);

            Assert.True(result.Items[0].CreatedAt >= result.Items[1].CreatedAt);
            Assert.True(result.Items[1].CreatedAt >= result.Items[2].CreatedAt);
        }
    }

    [Fact]
    public async Task GetPagedAsync_SameCreatedAt_OrdersByIdDescending()
    {
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
    .UseInMemoryDatabase(Guid.NewGuid().ToString())
    .Options;

        var startTime = new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero);
        var timeProvider = new FakeTimeProvider(startTime);

        using (var context = new HelpdeskDbContext(options))
        {
            var ticket1 = new Ticket(
                "Network Issue",
                "Network connection failed",
                TicketPriority.Critical,
                timeProvider);

            var ticket2 = new Ticket(
                "Printer Issue",
                "Printer is not responding",
                TicketPriority.Medium,
                timeProvider);

            timeProvider.Advance(TimeSpan.FromHours(2));

            var ticket3 = new Ticket(
                "Database Error",
                "Database connection failed",
                TicketPriority.Critical,
                timeProvider);

            context.Tickets.AddRange(ticket1, ticket2, ticket3);
            await context.SaveChangesAsync();
        }

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            SortBy = "createdAt",
            SortDirection = "desc"
        };

        using (var verificationContext = new HelpdeskDbContext(options))
        {
            var repository = new EfTicketRepository(verificationContext);
            var result = await repository.GetPagedAsync(parameters);

            Assert.Equal(3, result.TotalCount);
            Assert.Equal(3, result.Items.Count);

            Assert.Equal("Database Error", result.Items[0].Title);
            Assert.Equal("Printer Issue", result.Items[1].Title);
            Assert.Equal("Network Issue", result.Items[2].Title);

            Assert.Equal(result.Items[1].CreatedAt, result.Items[2].CreatedAt);
            Assert.True(result.Items[1].Id > result.Items[2].Id);
        }
    }


    [Fact]
    public async Task GetPagedAsync_SortByCreatedAtDescending_ReturnsCorrectOrder()
    {
        var repository = new FakeTicketRepository();
        var startTime = new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero);

        var timeProvider = new FakeTimeProvider(startTime);

        var ticket1 = new Ticket(
            "Network Issue",
            "Network connection failed",
            TicketPriority.Critical,
            timeProvider);

        timeProvider.Advance(TimeSpan.FromHours(1));

        var ticket2 = new Ticket(
            "Database Error",
            "Database connection failed",
            TicketPriority.Critical,
            timeProvider);

        timeProvider.Advance(TimeSpan.FromHours(1));

        var ticket3 = new Ticket(
            "Printer Issue",
            "Printer is not responding",
            TicketPriority.Medium,
            timeProvider);

        repository.Tickets.AddRange(new[] { ticket3, ticket1, ticket2 });

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            SortBy = "createdAt",
            SortDirection = "desc"
        };

        var result = await repository.GetPagedAsync(parameters);

        Assert.Equal(3, result.TotalCount);
        Assert.Equal(3, result.Items.Count);
        Assert.Equal(1, result.TotalPages);

        Assert.Equal("Printer Issue", result.Items[0].Title);
        Assert.Equal("Database Error", result.Items[1].Title);
        Assert.Equal("Network Issue", result.Items[2].Title);

        Assert.Equal(startTime.AddHours(2), result.Items[0].CreatedAt);
        Assert.Equal(startTime.AddHours(1), result.Items[1].CreatedAt);
        Assert.Equal(startTime, result.Items[2].CreatedAt);
    }

    [Fact]
    public void Add_ValidTicket_PersistsSlaDeadline()
    {
        // Arrange
        var databaseName = Guid.NewGuid().ToString();
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));
        var startTime = timeProvider.GetUtcNow();

        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        var ticket = new Ticket(
            "Persistent Ticket",
            "İkinci context üzerinden okunacak.",
            TicketPriority.High,
            timeProvider);

        // Act
        using (var context = new HelpdeskDbContext(options))
        {
            var repository = new EfTicketRepository(context);
            repository.Add(ticket);
        }

        // Assert
        using (var readContext = new HelpdeskDbContext(options))
        {
            var savedTicket = readContext.Tickets
                .AsNoTracking()
                .FirstOrDefault();

            Assert.NotNull(savedTicket);
            Assert.Equal(startTime.AddHours(8), savedTicket.SlaDeadline);
        }
    }

    [Fact]
    public async Task GetOverdueUnescalatedAsync_ReturnsOnlyOverdueOpenUnescalatedTickets()
    {
        // Arrange
        var startTime = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var fakeTime = new FakeTimeProvider(startTime);
        var now = startTime.AddHours(9);
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var overdueOpen = new Ticket(
            "Overdue open",
            "Açıklama",
            TicketPriority.High,
            fakeTime);

        var notOverdue = new Ticket(
            "Not overdue",
            "Açıklama",
            TicketPriority.Low,
            fakeTime);

        var overdueResolved = new Ticket(
            "Overdue resolved",
            "Açıklama",
            TicketPriority.High,
            fakeTime);

        overdueResolved.Assign(5);
        overdueResolved.StartProgress();
        overdueResolved.Resolve();

        var alreadyEscalated = new Ticket(
            "Already escalated",
            "Açıklama",
            TicketPriority.High,
            fakeTime);

        alreadyEscalated.Escalate(now);

        using (var context = new HelpdeskDbContext(options))
        {
            context.Tickets.AddRange(overdueOpen, notOverdue, overdueResolved, alreadyEscalated);
            await context.SaveChangesAsync();
        }

        // Act
        using var queryContext = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(queryContext);
        var result = await repository.GetOverdueUnescalatedAsync(now, batchSize: 100);

        // Assert
        var ticket = Assert.Single(result);
        Assert.Equal("Overdue open", ticket.Title);
    }
}