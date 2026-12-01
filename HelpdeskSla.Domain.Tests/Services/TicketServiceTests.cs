using HelpdeskSla.Api.Controllers;
using HelpdeskSla.Application.Common;
using HelpdeskSla.Application.Common.Options;
using HelpdeskSla.Application.Services;
using HelpdeskSla.Domain.Entities;
using HelpdeskSla.Domain.Enums;
using HelpdeskSla.Domain.Exceptions;
using HelpdeskSla.Domain.Tests.Fakes;
using HelpdeskSla.Infrastructure.Persistence;
using HelpdeskSla.Infrastructure.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace HelpdeskSla.Domain.Tests.Services;

public class TicketServiceTests
{
    private static void SetTicketId(Ticket ticket, int id)
    {
        var property = typeof(Ticket).GetProperty(nameof(Ticket.Id))!;

        property.SetValue(ticket, id);
    }

    [Fact]
    public async Task CreateTicketAsync_ValidInputs_ShouldReturnOpenTicket()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var ticket = await service.CreateTicketAsync(
            "Sunucu çalışmıyor",
            "Sunucuya erişilemiyor",
            TicketPriority.High);

        // Assert
        Assert.Equal("Sunucu çalışmıyor", ticket.Title);
        Assert.Equal("Sunucuya erişilemiyor", ticket.Description);
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(TicketStatus.Open, ticket.Status);
    }

    [Fact]
    public async Task AssignTicket_OpenTicket_ShouldAssignUser()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = await service.CreateTicketAsync(
            "Sunucu çalışmıyor",
            "Sunucuya erişilemiyor",
            TicketPriority.High);

        // Act
        service.AssignTicket(ticket, 5);

        // Assert
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(TicketStatus.Assigned, ticket.Status);
    }

    [Fact]
    public async Task CreateTicketAsync_EmptyTitle_ShouldThrowArgumentException()
    {
        // Arrange 
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateTicketAsync(
                "",
                "Sunucuya erişilemiyor",
                TicketPriority.Low));

        // Assert
        Assert.Equal("title", exception.ParamName); 
    }

    [Fact]
    public async Task AssignTicket_InvalidUserId_ShouldThrowArgumentOutOfRangeException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = await service.CreateTicketAsync(
            "Sunucu çalışmıyor",
            "Sunucuya erişilemiyor",
            TicketPriority.High);

        // Act
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => 
            service.AssignTicket(ticket, -1));

        // Assert
        Assert.Equal("userId", exception.ParamName);
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Null(ticket.AssignedUserId);
    }

    [Fact]
    public async Task AssignTicket_AlreadyAssignedTicket_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = await service.CreateTicketAsync(
            "Sunucu çalışmıyor",
            "Sunucuya erişilemiyor",
            TicketPriority.High);

        service.AssignTicket(ticket, 5);

        // Act
        Assert.Throws<TicketInvalidStateException>(() =>
            service.AssignTicket(ticket, 10));

        // Assert
        Assert.Equal(TicketStatus.Assigned, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
    }

    [Fact]
    public async Task CreateTicketAsync_ValidInputs_ShouldAddTicketToRepository()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var ticket = await service.CreateTicketAsync(
            "Sunucu çalışmıyor",
            "Sunucuya erişilemiyor",
            TicketPriority.High);

        // Assert
        Assert.Single(repository.Tickets);
        Assert.Same(ticket, repository.Tickets[0]);
    }

    [Fact]
    public void Constructor_NullRepository_ShouldThrowArgumentNullException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();

        // Act
        var exception = Assert.Throws<ArgumentNullException>(() => 
            new TicketService(null!, unitOfWork, TestSlaPolicy.Default, TimeProvider.System));

        // Assert
        Assert.Equal("repository", exception.ParamName);
    }

    [Fact]
    public async Task CreateTicketAsync_RepositoryThrows_ShouldPropagateException()
    {
        // Arrange
        var repository = new ThrowingTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => 
            service.CreateTicketAsync(
                "Sunucu çalışmıyor",
                "Sunucuya erişilemiyor",
                TicketPriority.High));

        // Assert
        Assert.Equal("Repository kayıt işlemi başarısız.", exception.Message);
    }

    [Fact]
    public async Task GetTicketByIdAsync_NonExistingTicket_ReturnsNull()
    {
        // Arrange
        var repository = new InMemoryTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var tickets = await service.GetTicketByIdAsync(999);

        // Assert
        Assert.Null(tickets);
    }

    [Fact]
    public async Task GetAllTicketsAsync_WithTwoTickets_ReturnsBothTickets()
    {
        // Arrange
        var repository = new InMemoryTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket1 = new Ticket(
            "Yazıcı Arızası",
            "Yazıcı çalışmıyor.",
            TicketPriority.Low);

        var ticket2 = new Ticket(
            "İnternet Sorunu",
            "İnternet bağlantısı kesiliyor.",
            TicketPriority.High);

        await repository.AddAsync(ticket1);
        await repository.AddAsync(ticket2);

        // Act
        var tickets = await service.GetAllTicketsAsync();

        // Assert
        Assert.Equal(2, tickets.Count);
        Assert.Contains(tickets, t => t.Title == "Yazıcı Arızası");
        Assert.Contains(tickets, t => t.Title == "İnternet Sorunu");
    }

    [Fact]
    public async Task GetTicketByIdAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var repository = new InMemoryTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => 
            service.GetTicketByIdAsync(1, cts.Token));
    }

    [Fact]
    public async Task CreateTicketAsync_ValidData_ReturnsCreatedTicket()
    {
        // Arrange
        var repository = new InMemoryTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var ticket = await service.CreateTicketAsync(
            "Async Ticket",
            "Asenkron oluşturma testi",
            TicketPriority.High);

        // Assert
        Assert.NotNull(ticket);
        Assert.Equal("Async Ticket", ticket.Title);
        Assert.Equal(TicketPriority.High, ticket.Priority);

        var savedTicket = Assert.Single(await repository.GetAllAsync());
        Assert.Same(ticket, savedTicket);

        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task CreateTicketAsync_CanceledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var repository = new InMemoryTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.CreateTicketAsync(
                "Canceled Ticket",
                "İptal edilen kayıt testi",
                TicketPriority.Critical,
                cts.Token));

        Assert.Empty(await repository.GetAllAsync());
    }

    [Fact]
    public async Task UpdateTicketTitleAsync_ExistingTicket_UpdatesDatabase()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);
        var unitOfWork = new EfUnitOfWork(context);

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Eski Başlık",
            "Başlık güncelleme testi",
            TicketPriority.High);

        await repository.AddAsync(ticket);

        var expectedRowVersion = new byte[8]
        {
            1, 0, 0, 0, 0, 0, 0, 0
        };

        context.Entry(ticket)
            .Property(t => t.RowVersion)
            .CurrentValue = expectedRowVersion;
        await context.SaveChangesAsync();

        // Act
        var updatedTicket = await service.UpdateTicketTitleAsync(ticket.Id, "Yeni Başlık", expectedRowVersion);

        // Assert
        Assert.NotNull(updatedTicket);
        Assert.Equal("Yeni Başlık", updatedTicket.Title);

        using var newContext = new HelpdeskDbContext(options);

        var savedTicket = await newContext.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == ticket.Id);

        Assert.NotNull(savedTicket);
        Assert.Equal("Yeni Başlık", savedTicket.Title);
    }

    [Fact]
    public async Task UpdateTicketTitleAsync_NonExistingTicket_ThrowsKeyNotFoundException()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);
        var unitOfWork = new EfUnitOfWork(context);

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act & Assert
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.UpdateTicketTitleAsync(999, "Yeni Başlık", new byte[8]));
    }

    [Fact]
    public async Task UpdateTicketTitleAsync_EmptyTitle_ThrowsArgumentException()
    {
        // Arrange 
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var context = new HelpdeskDbContext(options);
        var repository = new EfTicketRepository(context);
        var unitOfWork = new EfUnitOfWork(context);

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Eski Başlık",
            "Başlık güncelleme testi",
            TicketPriority.High);

        await repository.AddAsync(ticket);
        await context.SaveChangesAsync();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateTicketTitleAsync(ticket.Id, "", new byte[8]));

        using var verificationContext = new HelpdeskDbContext(options);

        var savedTicket = await verificationContext.Tickets
            .AsNoTracking()
            .FirstAsync(t => t.Id == ticket.Id);

        Assert.Equal("Eski Başlık", savedTicket.Title);
    }

    [Fact]
    public void Constructor_NullUnitOfWork_ShouldThrowArgumentNullException()
    {
        // Arrange
        var repository = new InMemoryTicketRepository();

        // Act
        var exception =  Assert.Throws<ArgumentNullException>(() => 
            new TicketService(repository, null!, TestSlaPolicy.Default, TimeProvider.System));

        // Assert
        Assert.Equal("unitOfWork", exception.ParamName);
    }

    [Fact]
    public async Task GetTicketByIdAsync_InvalidId_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => 
            service.GetTicketByIdAsync(0));

        // Assert
        Assert.Equal("id", exception.ParamName);
    }

    [Fact]
    public async Task GetTicketByIdAsync_TicketNotFound_ReturnsNull()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.GetTicketByIdAsync(9999);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetTicketByIdAsync_ExistingTicket_ReturnsTicket()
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

        var ticketId = ticket.Id;

        // Act
        using var newContext = new HelpdeskDbContext(options);
        
        var repository = new EfTicketRepository(newContext);
        var unitOfWork = new EfUnitOfWork(newContext);

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var result = await service.GetTicketByIdAsync(ticketId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(ticketId, result.Id);
        Assert.Equal("Yazıcı Arızası", result.Title);
        Assert.Equal(TicketPriority.Medium, result.Priority);
    }

    [Fact]
    public async Task GetAllTicketsAsync_EmptyRepository_ReturnsEmptyList()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.GetAllTicketsAsync();

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAllTicketsAsync_MultipleTickets_ReturnsAllTickets()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket1 = new Ticket(
            "Network Issue",
            "Network connection failed",
            TicketPriority.High);

        var ticket2 = new Ticket(
            "Printer Issue",
            "Printer is not responding",
            TicketPriority.Medium);

        var ticket3 = new Ticket(
            "Database Error",
            "Database connection failed",
            TicketPriority.Critical);

        repository.Add(ticket1);
        repository.Add(ticket2);
        repository.Add(ticket3);

        var result = await service.GetAllTicketsAsync();

        Assert.Equal(3, result.Count);
        Assert.Contains(ticket1, result);
        Assert.Contains(ticket2, result);
        Assert.Contains(ticket3, result);
        Assert.Equal(TicketPriority.High, ticket1.Priority);
        Assert.Equal(TicketPriority.Medium, ticket2.Priority);
        Assert.Equal(TicketPriority.Critical, ticket3.Priority);
    }

    [Fact]
    public async Task GetPagedTicketsAsync_EmptyRepository_ReturnsEmptyPage()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            SortBy = "id",
            SortDirection = "asc"
        };

        // Act
        var result = await service.GetPagedTicketsAsync(parameters);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result.Items);
        Assert.Equal(1, result.PageNumber);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public async Task GetPagedTicketsAsync_InvalidParameters_ThrowsArgumentOutOfRangeException(int pageNumber, int pageSize)
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var parameters = new TicketQueryParameters
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            SortBy = "id",
            SortDirection = "asc"
        };

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.GetPagedTicketsAsync(parameters));
    }

    [Fact]
    public async Task GetPagedTicketsAsync_StatusFilter_ReturnsOnlyOpenTickets()
    {
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();

        var ticket1 = new Ticket(
            "Network Issue",
            "Network connection failed",
            TicketPriority.High);

        ticket1.Assign(5);
        ticket1.StartProgress();

        var ticket2 = new Ticket(
            "Printer Issue",
            "Printer is not responding",
            TicketPriority.Medium);

        var ticket3 = new Ticket(
            "Database Error",
            "Database connection failed",
            TicketPriority.Critical);

        repository.Tickets.Add(ticket1);
        repository.Tickets.Add(ticket2);
        repository.Tickets.Add(ticket3);
        await unitOfWork.SaveChangesAsync();

        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var parameters = new TicketQueryParameters
        {
            PageNumber = 1,
            PageSize = 10,
            Status = TicketStatus.Open
        };

        var result = await service.GetPagedTicketsAsync(parameters);

        Assert.NotNull(result);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, ticket => Assert.Equal(TicketStatus.Open, ticket.Status));
    }

    [Fact]
    public async Task GetPagedTicketsAsync_InvalidStatus_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var parameters = new TicketQueryParameters
        {
            Status = (TicketStatus)999
        };

        // Assert
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => 
            service.GetPagedTicketsAsync(parameters));
    }

    [Fact]
    public async Task GetPagedTicketsAsync_InvalidPriority_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);
        var controller = new TicketsController(service);

        var parameters = new TicketQueryParameters
        {
            Priority = (TicketPriority)999
        };

        // Act
        var result = await controller.GetAll(parameters, CancellationToken.None);

        // Assert
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);

        Assert.Equal(400, badRequest.StatusCode);
    }

    [Fact]
    public async Task GetPagedTicketsAsync_InvalidSortBy_ThrowsArgumentException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var parameters = new TicketQueryParameters
        {
            SortBy = "banana"
        };

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetPagedTicketsAsync(parameters));
    }

    [Fact]
    public async Task GetPagedTicketsAsync_InvalidSortDirection_ThrowsArgumentException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var parameters = new TicketQueryParameters
        {
            SortDirection = "fast"
        };

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetPagedTicketsAsync(parameters));
    }

    [Fact]
    public async Task AssignTicketAsync_ValidTicket_AssignsUserAndSavesChanges()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var result = await service.AssignTicketAsync(ticket.Id, 5);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketStatus.Assigned, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
    }

    [Fact]
    public async Task AssignTicketAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.AssignTicketAsync(999, 5);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task AssignTicketAsync_InvalidUserId_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => 
            service.AssignTicketAsync(ticket.Id, 0));

        // Assert
        Assert.Equal("userId", exception.ParamName);
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Null(ticket.AssignedUserId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task AssignTicketAsync_InProgressTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var exception = await Assert.ThrowsAsync<TicketInvalidStateException>(() => 
            service.AssignTicketAsync(ticket.Id, 10));

        // Assert
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task StartProgressAsync_AssignedTicket_StartsProgressAndSavesChanges()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var result = await service.StartProgressAsync(ticket.Id);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task StartProgressAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.StartProgressAsync(999);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task StartProgressAsync_OpenTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        await Assert.ThrowsAsync<TicketInvalidStateException>(() =>
            service.StartProgressAsync(ticket.Id));

        // Assert
        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Null(ticket.AssignedUserId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task WaitForCustomerAsync_InProgressTicket_ChangesStatusAndSaves()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var result = await service.WaitForCustomerAsync(ticket.Id);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketStatus.PendingCustomer, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task WaitForCustomerAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.WaitForCustomerAsync(999);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task WaitForCustomerAsync_AssignedTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        await Assert.ThrowsAsync<TicketInvalidStateException>(() =>
            service.WaitForCustomerAsync(ticket.Id));

        // Assert
        Assert.Equal(TicketStatus.Assigned, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ResumeProgressAsync_PendingCustomerTicket_ChangesStatusAndSaves()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();
        ticket.WaitForCustomer();

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var result = await service.ResumeProgressAsync(ticket.Id);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ResumeProgressAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.ResumeProgressAsync(999);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ResumeProgressAsync_InProgressTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        await Assert.ThrowsAsync<TicketInvalidStateException>(() => 
            service.ResumeProgressAsync(ticket.Id));

        // Assert
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ResolveTicketAsync_InProgressTicket_ChangesStatusAndSaves()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var result = await service.ResolveTicketAsync(ticket.Id);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.NotNull(ticket.ResolvedAt);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
        Assert.NotNull(ticket.ResolutionTime);
        Assert.Equal(5, ticket.AssignedUserId);
    }

    [Fact]
    public async Task ResolveTicketAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.ResolveTicketAsync(999);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ResolveTicketAsync_AlreadyResolvedTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();
        ticket.Resolve();

        var originalResolvedAt = ticket.ResolvedAt;

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        await Assert.ThrowsAsync<TicketInvalidStateException>(() =>
            service.ResolveTicketAsync(ticket.Id));

        // Assert
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
        Assert.Equal(originalResolvedAt, ticket.ResolvedAt);
    }

    [Fact]
    public async Task CloseTicketAsync_ResolvedTicket_ChangesStatusAndSaves()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();
        ticket.Resolve();

        var originalResolvedAt = ticket.ResolvedAt;
        var originalResolutionTime = ticket.ResolutionTime;
        var originalIsSlaBreached = ticket.IsSlaBreached;

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        var result = await service.CloseTicketAsync(ticket.Id);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal(5, ticket.AssignedUserId);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);

        Assert.Equal(originalResolvedAt, ticket.ResolvedAt);
        Assert.Equal(originalResolutionTime, ticket.ResolutionTime);
        Assert.Equal(originalIsSlaBreached, ticket.IsSlaBreached);
    }

    [Fact]
    public async Task CloseTicketAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.CloseTicketAsync(999);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task CloseTicketAsync_AlreadyClosedTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Network connection problem",
            "User cannot connect to the network",
            TicketPriority.High);

        ticket.Assign(5);
        ticket.StartProgress();
        ticket.Resolve();
        ticket.Close();

        var originalResolvedAt = ticket.ResolvedAt;
        var originalResolutionTime = ticket.ResolutionTime;
        var originalIsSlaBreached = ticket.IsSlaBreached;

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        await Assert.ThrowsAsync<TicketInvalidStateException>(() =>
            service.CloseTicketAsync(ticket.Id));

        // Assert
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal(originalIsSlaBreached, ticket.IsSlaBreached);
        Assert.Equal(originalResolutionTime, ticket.ResolutionTime);
        Assert.Equal(originalResolvedAt, ticket.ResolvedAt);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task GetPagedTicketsAsync_NullParameters_ThrowsArgumentNullException()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => 
            service.GetPagedTicketsAsync((TicketQueryParameters)null!));
    
        // Assert
        Assert.Equal("parameters", exception.ParamName);
    }

    [Fact]
    public void Constructor_NullSlaPolicy_ShouldThrowArgumentNullException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repository = new FakeTicketRepository();

        // Act
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new TicketService(repository, unitOfWork, null!, TimeProvider.System));

        // Assert
        Assert.Equal("slaPolicy", exception.ParamName);
    }

    [Fact]
    public void Constructor_NullTimeProvider_ShouldThrowArgumentNullException()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var repository = new FakeTicketRepository();

        // Act
        var exception = Assert.Throws<ArgumentNullException>(() =>
            new TicketService(repository, unitOfWork, TestSlaPolicy.Default, null!));

        // Assert
        Assert.Equal("timeProvider", exception.ParamName);
    }

    [Fact]
    public async Task CreateTicketAsync_UsesConfiguredSlaTarget()
    {
        // Arrange
        var startTime = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        var fakeTime = new FakeTimeProvider(startTime);

        var slaPolicy = new SlaPolicy(Options.Create(new SlaOptions
        {
            CriticalHours = 4,
        }));

        var service = new TicketService(new FakeTicketRepository(), new FakeUnitOfWork(), slaPolicy, fakeTime);

        // Act
        var ticket = await service.CreateTicketAsync(
            "Sunucu çalışmıyor.",
            "Üretim sunucusuna erişilemiyor",
            TicketPriority.Critical);

        // Assert
        Assert.Equal(startTime.AddHours(4), ticket.SlaDeadline);
    }

    [Fact]
    public async Task ChangePriorityAsync_ExistingTicket_UsesConfiguredSlaTargetAndSaves()
    {
        // Arrange
        var startTime = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        var fakeTime = new FakeTimeProvider(startTime);

        var slaPolicy = new SlaPolicy(Options.Create(new SlaOptions
        {
            CriticalHours = 4,
        }));

        var repositoy = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repositoy, unitOfWork, slaPolicy, fakeTime);

        var ticket = new Ticket(
            "Sunucu çalışmıyor.",
            "Üretim sunucusuna erişilemiyor",
            TicketPriority.Medium,
            fakeTime);

        SetTicketId(ticket, 1);
        repositoy.Tickets.Add(ticket);

        // Act
        var result = await service.ChangePriorityAsync(ticket.Id, TicketPriority.Critical);

        // Assert
        Assert.True(result);
        Assert.Equal(TicketPriority.Critical, ticket.Priority);
        Assert.Equal(startTime.AddHours(4), ticket.SlaDeadline);
        Assert.Equal(1, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ChangePriorityAsync_TicketNotFound_ReturnsFalseWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        // Act
        var result = await service.ChangePriorityAsync(999, TicketPriority.Critical);

        // Assert
        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }

    [Fact]
    public async Task ChangePriorityAsync_ResolvedTicket_ThrowsWithoutSaving()
    {
        // Arrange
        var repository = new FakeTicketRepository();
        var unitOfWork = new FakeUnitOfWork();
        var service = new TicketService(repository, unitOfWork, TestSlaPolicy.Default, TimeProvider.System);

        var ticket = new Ticket(
            "Sunucu çalışmıyor.",
            "Üretim sunucusuna erişilemiyor",
            TicketPriority.Medium);

        ticket.Assign(5);
        ticket.StartProgress();
        ticket.Resolve();

        SetTicketId(ticket, 15);
        repository.Tickets.Add(ticket);

        // Act
        await Assert.ThrowsAsync<TicketInvalidStateException>(() =>
            service.ChangePriorityAsync(ticket.Id, TicketPriority.Critical));

        // Assert
        Assert.Equal(TicketPriority.Medium, ticket.Priority);
        Assert.Equal(0, unitOfWork.SaveChangesCallCount);
    }
}