using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class EndToEndCommunityStatusFlowTests
{
    [Fact]
    public async Task FullFlow_Deactivate_HidesCommunity_PresidentLosesAccess_Reactivate()
    {
        await using var factory = new ApiFactory();
        await factory.InitializeAsync();
        var actors = await EndToEndSeed.SeedBaseActorsAsync(factory);

        using var adminClient = factory.CreateClient();
        await factory.LoginAsync(adminClient, actors.AdminEmail, actors.AdminPass);

        var createCommResp = await adminClient.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Pasifleştirme Akış Topluluğu",
            foundedYear = 2019,
            description = "Pasife alma ve yeniden aktifleştirme testi.",
            academicAdvisor = "Dr. Pasif Danışman",
            contactInfo = "e2e-pasif@universite.example",
            presidentUserId = actors.CandidateUserId
        });
        Assert.Equal(HttpStatusCode.Created, createCommResp.StatusCode);
        using var commDoc = JsonDocument.Parse(await createCommResp.Content.ReadAsStringAsync());
        var communityId = commDoc.RootElement.GetProperty("id").GetInt32();

        using var presClient = factory.CreateClient();
        await factory.LoginAsync(presClient, actors.CandidateEmail, actors.CandidatePass);

        using var studentClient = factory.CreateClient();
        await factory.LoginAsync(studentClient, actors.StudentEmail, actors.StudentPass);

        // Başlangıçta öğrenci topluluğu görür, başkan erişebilir
        Assert.Equal(HttpStatusCode.OK, (await studentClient.GetAsync($"/api/communities/{communityId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await presClient.GetAsync($"/api/president/communities/{communityId}/members")).StatusCode);

        // Admin topluluğu pasife alır
        var deactivateResp = await adminClient.PostAsJsonAsync($"/api/admin/communities/{communityId}/deactivate", new
        {
            reason = "Dönem boyunca faaliyet yürütülmedi."
        });
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);

        // Öğrenci listesinde görünmez, detayına erişemez
        var listHiddenResp = await studentClient.GetAsync("/api/communities");
        Assert.Equal(HttpStatusCode.OK, listHiddenResp.StatusCode);
        using var listHiddenDoc = JsonDocument.Parse(await listHiddenResp.Content.ReadAsStringAsync());
        Assert.DoesNotContain(listHiddenDoc.RootElement.EnumerateArray(), c => c.GetProperty("id").GetInt32() == communityId);

        var detailHiddenResp = await studentClient.GetAsync($"/api/communities/{communityId}");
        Assert.False(detailHiddenResp.IsSuccessStatusCode);

        // Başkanın erişimi kesilir (403)
        var presAfterDeactivate = await presClient.GetAsync($"/api/president/communities/{communityId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, presAfterDeactivate.StatusCode);

        // Admin topluluğu yeniden aktifleştirir
        var activateResp = await adminClient.PostAsync($"/api/admin/communities/{communityId}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activateResp.StatusCode);
        using var activatedDoc = JsonDocument.Parse(await activateResp.Content.ReadAsStringAsync());
        Assert.Equal("Active", activatedDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, activatedDoc.RootElement.GetProperty("president").ValueKind);

        // Öğrenci topluluğu tekrar görür
        var listVisibleResp = await studentClient.GetAsync("/api/communities");
        Assert.Equal(HttpStatusCode.OK, listVisibleResp.StatusCode);
        using var listVisibleDoc = JsonDocument.Parse(await listVisibleResp.Content.ReadAsStringAsync());
        Assert.Contains(listVisibleDoc.RootElement.EnumerateArray(), c => c.GetProperty("id").GetInt32() == communityId);
    }
}
