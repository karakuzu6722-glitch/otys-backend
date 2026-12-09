using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class EndToEndApplicationFlowTests
{
    [Fact]
    public async Task FullFlow_AdminCreatesCommunity_StudentApplies_PresidentApproves_StudentSeesMembership()
    {
        await using var factory = new ApiFactory();
        await factory.InitializeAsync();
        var actors = await EndToEndSeed.SeedBaseActorsAsync(factory);

        // 1. Admin topluluğu başkanla birlikte oluşturur
        using var adminClient = factory.CreateClient();
        await factory.LoginAsync(adminClient, actors.AdminEmail, actors.AdminPass);

        var createCommResp = await adminClient.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Uçtan Uca Yazılım Topluluğu",
            foundedYear = 2023,
            description = "Uçtan uca akış testi topluluğu.",
            academicAdvisor = "Dr. Test Danışmanı",
            contactInfo = "e2e-yazilim@universite.example",
            presidentUserId = actors.CandidateUserId
        });
        Assert.Equal(HttpStatusCode.Created, createCommResp.StatusCode);
        using var createCommDoc = JsonDocument.Parse(await createCommResp.Content.ReadAsStringAsync());
        var communityId = createCommDoc.RootElement.GetProperty("id").GetInt32();

        // 2. Öğrenci topluluğu görür ve başvurur
        using var studentClient = factory.CreateClient();
        await factory.LoginAsync(studentClient, actors.StudentEmail, actors.StudentPass);

        var listResp = await studentClient.GetAsync("/api/communities");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
        Assert.Contains(listDoc.RootElement.EnumerateArray(), c => c.GetProperty("id").GetInt32() == communityId);

        var applyResp = await studentClient.PostAsync($"/api/communities/{communityId}/applications", null);
        Assert.Equal(HttpStatusCode.Created, applyResp.StatusCode);
        using var applyDoc = JsonDocument.Parse(await applyResp.Content.ReadAsStringAsync());
        var applicationId = applyDoc.RootElement.GetProperty("id").GetInt32();

        // 3. Başkan giriş yapar, başvuruyu listeler ve onaylar
        using var presClient = factory.CreateClient();
        await factory.LoginAsync(presClient, actors.CandidateEmail, actors.CandidatePass);

        var pendingResp = await presClient.GetAsync($"/api/president/communities/{communityId}/applications?status=Pending");
        Assert.Equal(HttpStatusCode.OK, pendingResp.StatusCode);
        using var pendingDoc = JsonDocument.Parse(await pendingResp.Content.ReadAsStringAsync());
        Assert.Contains(pendingDoc.RootElement.EnumerateArray(), a => a.GetProperty("id").GetInt32() == applicationId);

        var approveResp = await presClient.PostAsync($"/api/president/communities/{communityId}/applications/{applicationId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);

        // 4. Öğrenci aktif üyeliğini /api/me/memberships ve topluluk detayında görür
        var membershipsResp = await studentClient.GetAsync("/api/me/memberships");
        Assert.Equal(HttpStatusCode.OK, membershipsResp.StatusCode);
        using var membershipsDoc = JsonDocument.Parse(await membershipsResp.Content.ReadAsStringAsync());
        Assert.Contains(
            membershipsDoc.RootElement.GetProperty("active").EnumerateArray(),
            m => m.GetProperty("communityId").GetInt32() == communityId);

        var detailResp = await studentClient.GetAsync($"/api/communities/{communityId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        using var detailDoc = JsonDocument.Parse(await detailResp.Content.ReadAsStringAsync());
        Assert.Equal("Member", detailDoc.RootElement.GetProperty("currentUserStatus").GetString());
    }
}
