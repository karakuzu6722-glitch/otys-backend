using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class EndToEndEventFlowTests
{
    [Fact]
    public async Task FullFlow_PresidentCreatesEvent_StudentSeesEvent_ThenCompletedAfterEnd()
    {
        await using var factory = new ApiFactory();
        await factory.InitializeAsync();
        var actors = await EndToEndSeed.SeedBaseActorsAsync(factory);

        using var adminClient = factory.CreateClient();
        await factory.LoginAsync(adminClient, actors.AdminEmail, actors.AdminPass);

        var createCommResp = await adminClient.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Etkinlik Akış Topluluğu",
            foundedYear = 2022,
            description = "Etkinlik testi topluluğu.",
            academicAdvisor = "Dr. Etkinlik Danışmanı",
            contactInfo = "e2e-etkinlik@universite.example",
            presidentUserId = actors.CandidateUserId
        });
        Assert.Equal(HttpStatusCode.Created, createCommResp.StatusCode);
        using var commDoc = JsonDocument.Parse(await createCommResp.Content.ReadAsStringAsync());
        var communityId = commDoc.RootElement.GetProperty("id").GetInt32();

        // Başkan etkinlik oluşturur (onay kapalı → Published)
        using var presClient = factory.CreateClient();
        await factory.LoginAsync(presClient, actors.CandidateEmail, actors.CandidatePass);

        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var createEventResp = await presClient.PostAsJsonAsync($"/api/president/communities/{communityId}/events", new
        {
            name = "Güz Semineri",
            description = "Teknik seminer.",
            location = "Konferans Salonu",
            startTime = now.AddHours(2),
            endTime = now.AddHours(4)
        });
        Assert.Equal(HttpStatusCode.Created, createEventResp.StatusCode);
        using var eventDoc = JsonDocument.Parse(await createEventResp.Content.ReadAsStringAsync());
        var eventId = eventDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Published", eventDoc.RootElement.GetProperty("status").GetString());

        // Öğrenci Published olarak görür
        using var studentClient = factory.CreateClient();
        await factory.LoginAsync(studentClient, actors.StudentEmail, actors.StudentPass);

        var beforeDetailResp = await studentClient.GetAsync($"/api/events/{eventId}");
        Assert.Equal(HttpStatusCode.OK, beforeDetailResp.StatusCode);
        using var beforeDetailDoc = JsonDocument.Parse(await beforeDetailResp.Content.ReadAsStringAsync());
        Assert.Equal("Published", beforeDetailDoc.RootElement.GetProperty("status").GetString());

        // Bitiş zamanı geçince (BR-08) otomatik Completed olur
        factory.Clock.Advance(TimeSpan.FromHours(5));

        var afterDetailResp = await studentClient.GetAsync($"/api/events/{eventId}");
        Assert.Equal(HttpStatusCode.OK, afterDetailResp.StatusCode);
        using var afterDetailDoc = JsonDocument.Parse(await afterDetailResp.Content.ReadAsStringAsync());
        Assert.Equal("Completed", afterDetailDoc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task FullFlow_EventApprovalEnabled_PendingUntilAdminApproves()
    {
        await using var factory = new ApprovalEnabledApiFactory();
        await factory.InitializeAsync();
        var actors = await EndToEndSeed.SeedBaseActorsAsync(factory);

        using var adminClient = factory.CreateClient();
        await factory.LoginAsync(adminClient, actors.AdminEmail, actors.AdminPass);

        var createCommResp = await adminClient.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Onaylı Etkinlik Topluluğu",
            foundedYear = 2021,
            description = "Onay akışı testi topluluğu.",
            academicAdvisor = "Dr. Onay Danışmanı",
            contactInfo = "e2e-onay@universite.example",
            presidentUserId = actors.CandidateUserId
        });
        Assert.Equal(HttpStatusCode.Created, createCommResp.StatusCode);
        using var commDoc = JsonDocument.Parse(await createCommResp.Content.ReadAsStringAsync());
        var communityId = commDoc.RootElement.GetProperty("id").GetInt32();

        // Başkan etkinlik oluşturur → PendingApproval
        using var presClient = factory.CreateClient();
        await factory.LoginAsync(presClient, actors.CandidateEmail, actors.CandidatePass);

        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var createEventResp = await presClient.PostAsJsonAsync($"/api/president/communities/{communityId}/events", new
        {
            name = "Onay Bekleyen Atölye",
            description = "Uygulamalı eğitim.",
            location = "Lab 1",
            startTime = now.AddDays(3),
            endTime = now.AddDays(3).AddHours(2)
        });
        Assert.Equal(HttpStatusCode.Created, createEventResp.StatusCode);
        using var eventDoc = JsonDocument.Parse(await createEventResp.Content.ReadAsStringAsync());
        var eventId = eventDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("PendingApproval", eventDoc.RootElement.GetProperty("status").GetString());

        // Öğrenci henüz görmez
        using var studentClient = factory.CreateClient();
        await factory.LoginAsync(studentClient, actors.StudentEmail, actors.StudentPass);

        var eventsBefore = await studentClient.GetAsync("/api/events");
        Assert.Equal(HttpStatusCode.OK, eventsBefore.StatusCode);
        using var beforeDoc = JsonDocument.Parse(await eventsBefore.Content.ReadAsStringAsync());
        Assert.DoesNotContain(beforeDoc.RootElement.EnumerateArray(), e => e.GetProperty("id").GetInt32() == eventId);

        // Admin bekleyenler listesinde görür ve onaylar
        var pendingResp = await adminClient.GetAsync("/api/admin/events/pending");
        Assert.Equal(HttpStatusCode.OK, pendingResp.StatusCode);
        using var pendingDoc = JsonDocument.Parse(await pendingResp.Content.ReadAsStringAsync());
        Assert.Contains(pendingDoc.RootElement.EnumerateArray(), e => e.GetProperty("id").GetInt32() == eventId);

        var approveResp = await adminClient.PostAsync($"/api/admin/events/{eventId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);

        // Onay sonrası öğrenci görür
        var eventsAfter = await studentClient.GetAsync("/api/events");
        Assert.Equal(HttpStatusCode.OK, eventsAfter.StatusCode);
        using var afterDoc = JsonDocument.Parse(await eventsAfter.Content.ReadAsStringAsync());
        Assert.Contains(afterDoc.RootElement.EnumerateArray(), e => e.GetProperty("id").GetInt32() == eventId);
    }
}
