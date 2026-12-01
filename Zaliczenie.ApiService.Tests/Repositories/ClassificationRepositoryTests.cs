using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Enums;
using Zaliczenie.ApiService.Repositories;
using Zaliczenie.ApiService.Tests.TestInfrastructure;

namespace Zaliczenie.ApiService.Tests.Repositories;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public class ClassificationRepositoryTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GetQueue_Pending_ReturnsUnreviewedAiItems_HighestLevelFirstThenOldest()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();
        var officer = await db.UserAsync(role: UserRole.Officer);
        var now = DateTime.UtcNow;

        var lowOld = await db.AiClassificationAsync(
            await db.ReportAsync(resident),
            level: 1,
            createdAt: now.AddMinutes(-30)
        );
        var highNew = await db.AiClassificationAsync(
            await db.ReportAsync(resident),
            level: 4,
            createdAt: now.AddMinutes(-1)
        );
        var highOld = await db.AiClassificationAsync(
            await db.ReportAsync(resident),
            level: 4,
            createdAt: now.AddMinutes(-20)
        );
        var reviewed = await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3);
        await db.OfficerReviewAsync(reviewed, officer, level: 3);

        var queue = await new ClassificationRepository(db).GetQueue(
            reviewed: false,
            source: null,
            take: 50,
            default
        );

        Assert.Equal([highOld.Id, highNew.Id, lowOld.Id], queue.Select(q => q.Id));
        Assert.All(queue, q => Assert.Null(q.ReviewedAt));
    }

    [Fact]
    public async Task GetQueue_Reviewed_ContainsLatestOfficerReviewWithOfficerName()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();
        var officer = await db.UserAsync(displayName: "Piotr Oficer", role: UserRole.Officer);
        var ai = await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3);
        await db.AiClassificationAsync(await db.ReportAsync(resident), level: 2); // still pending
        await db.OfficerReviewAsync(ai, officer, level: 1);

        var queue = await new ClassificationRepository(db).GetQueue(true, null, 50, default);

        var item = Assert.Single(queue);
        Assert.Equal(ai.Id, item.Id);
        Assert.Equal((short)3, item.AiLevel);
        Assert.Equal((short)1, item.OfficerLevel);
        Assert.Equal("Piotr Oficer", item.OfficerName);
        Assert.NotNull(item.ReviewedAt);
    }

    [Theory]
    [InlineData("report")]
    [InlineData("track")]
    public async Task GetQueue_SourceFilter_ReturnsOnlyThatSource(string source)
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var fromReport = await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));
        var fromTrack = await db.AiClassificationAsync(track: await db.TrackAsync());

        var queue = await new ClassificationRepository(db).GetQueue(false, source, 50, default);

        var expected = source == "report" ? fromReport : fromTrack;
        Assert.Equal(expected.Id, Assert.Single(queue).Id);
    }

    [Fact]
    public async Task GetQueue_ThumbnailIsFirstPhoto_VideoIgnored()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var report = await db.ReportAsync(await db.UserAsync());
        await db.MediaAsync(report, MediaKind.Video);
        var photo = await db.MediaAsync(report, MediaKind.Photo);
        await db.AiClassificationAsync(report);

        var item = Assert.Single(
            await new ClassificationRepository(db).GetQueue(false, null, 50, default)
        );

        Assert.Equal(photo.Id, item.ThumbnailMediaId);
        Assert.Equal("Dron nad blokiem", item.ReportDescription);
    }

    [Fact]
    public async Task GetQueue_RespectsTake()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();

        for (var i = 0; i < 5; i++)
        {
            await db.AiClassificationAsync(await db.ReportAsync(resident));
        }

        var queue = await new ClassificationRepository(db).GetQueue(false, null, take: 3, default);

        Assert.Equal(3, queue.Count);
    }

    [Fact]
    public async Task GetAiById_ReturnsOnlyAiClassifications()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var ai = await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));
        var review = await db.OfficerReviewAsync(ai, await db.UserAsync(), level: 2);
        var repository = new ClassificationRepository(db);

        Assert.Equal(ai.Id, (await repository.GetAiById(ai.Id, default))?.Id);
        Assert.Null(await repository.GetAiById(review.Id, default));
        Assert.Null(await repository.GetAiById(999_999, default));
    }

    [Fact]
    public async Task TryAddOfficerReview_FirstSucceeds_SecondIsRejected()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var ai = await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));
        var officer = await db.UserAsync(role: UserRole.Officer);

        Classification Review(short level) =>
            new()
            {
                ReportId = ai.ReportId,
                ThreatLevel = level,
                Source = ClassificationSource.Officer,
                OfficerId = officer.Id,
                BasedOnAiId = ai.Id,
            };

        await using var first = database.NewContext();
        await using var second = database.NewContext();

        Assert.True(
            await new ClassificationRepository(first).TryAddOfficerReview(Review(1), default)
        );
        Assert.False(
            await new ClassificationRepository(second).TryAddOfficerReview(Review(4), default)
        );

        await using var check = database.NewContext();
        var saved = await check.Classifications.SingleAsync(c => c.BasedOnAiId == ai.Id);
        Assert.Equal((short)1, saved.ThreatLevel);
    }

    [Fact]
    public async Task TryAddOfficerReview_ConcurrentReviews_OnlyOneIsSaved()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var ai = await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()));
        var officer = await db.UserAsync(role: UserRole.Officer);

        var attempts = Enumerable
            .Range(0, 5)
            .Select(async i =>
            {
                await using var context = database.NewContext();
                return await new ClassificationRepository(context).TryAddOfficerReview(
                    new Classification
                    {
                        ReportId = ai.ReportId,
                        ThreatLevel = (short)(i % 5),
                        Source = ClassificationSource.Officer,
                        OfficerId = officer.Id,
                        BasedOnAiId = ai.Id,
                    },
                    default
                );
            });

        var results = await Task.WhenAll(attempts);

        Assert.Single(results, succeeded => succeeded);
        await using var check = database.NewContext();
        Assert.Equal(1, await check.Classifications.CountAsync(c => c.BasedOnAiId == ai.Id));
    }

    [Fact]
    public async Task GetLevels_CountsClassificationsPerLevelSinceDate()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();
        var now = DateTime.UtcNow;
        await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3, createdAt: now);
        await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3, createdAt: now);
        await db.AiClassificationAsync(await db.ReportAsync(resident), level: 0, createdAt: now);
        await db.AiClassificationAsync(
            await db.ReportAsync(resident),
            level: 4,
            createdAt: now.AddDays(-3)
        );

        var levels = (
            await new ClassificationRepository(db).GetLevels(now.AddHours(-1), default)
        ).ToDictionary(l => l.Level, l => l.Count);

        Assert.Equal(2, levels[3]);
        Assert.Equal(1, levels[0]);
        Assert.False(levels.ContainsKey(4));
    }

    [Fact]
    public async Task GetAiAgreement_CountsOfficerReviewsAndHowManyKeptAiLevel()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var resident = await db.UserAsync();
        var officer = await db.UserAsync(role: UserRole.Officer);
        var agreed = await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3);
        var changed = await db.AiClassificationAsync(await db.ReportAsync(resident), level: 3);
        await db.AiClassificationAsync(await db.ReportAsync(resident), level: 2); // not reviewed
        await db.OfficerReviewAsync(agreed, officer, level: 3);
        await db.OfficerReviewAsync(changed, officer, level: 0);

        var (total, agreedCount) = await new ClassificationRepository(db).GetAiAgreement(
            DateTime.UtcNow.AddHours(-1),
            default
        );

        Assert.Equal(2, total);
        Assert.Equal(1, agreedCount);
    }

    [Fact]
    public async Task GetForPanelReport_PrefersOfficerClassificationOverAi()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var report = await db.ReportAsync(await db.UserAsync());
        var ai = await db.AiClassificationAsync(report, level: 4);
        var review = await db.OfficerReviewAsync(ai, await db.UserAsync(), level: 1);
        var repository = new ClassificationRepository(db);

        Assert.Equal(review.Id, (await repository.GetForPanelReport(report.Id, default))?.Id);
        Assert.Equal(
            [review.Id, ai.Id],
            (await repository.GetForReportId([report.Id], default)).Select(c => c.Id)
        );
    }

    [Fact]
    public async Task ReportClassifications_OnlyThatReport_NewestFirst_WithOfficerName()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var report = await db.ReportAsync(await db.UserAsync());
        var officer = await db.UserAsync(displayName: "Piotr Oficer", role: UserRole.Officer);
        var now = DateTime.UtcNow;
        var ai = await db.AiClassificationAsync(report, level: 3, createdAt: now.AddMinutes(-5));
        var review = await db.OfficerReviewAsync(ai, officer, level: 1, createdAt: now);
        await db.AiClassificationAsync(await db.ReportAsync(await db.UserAsync()), level: 4);

        var list = await new ClassificationRepository(db).ReportClassifications(report.Id, default);

        Assert.Equal([review.Id, ai.Id], list.Select(c => c.Id));
        Assert.Equal("Officer", list[0].Source);
        Assert.Equal("Piotr Oficer", list[0].OfficerName);
        Assert.Equal(ai.Id, list[0].BasedOnAiId);
        Assert.Equal("Ai", list[1].Source);
        Assert.Null(list[1].OfficerName);
        Assert.Equal("heuristic", list[1].AiModel);
    }

    [Fact]
    public async Task AnyAsync_TrueOnlyForAiClassificationOfThatReport()
    {
        var database = await postgres.CreateDatabaseAsync();
        await using var db = database.NewContext();
        var report = await db.ReportAsync(await db.UserAsync());
        var otherReport = await db.ReportAsync(await db.UserAsync());
        var ai = await db.AiClassificationAsync(report);
        var review = await db.OfficerReviewAsync(ai, await db.UserAsync(), level: 1);
        var repository = new ClassificationRepository(db);

        Assert.True(await repository.AnyAsync(report.Id, ai.Id, default));
        Assert.False(await repository.AnyAsync(otherReport.Id, ai.Id, default));
        Assert.False(await repository.AnyAsync(report.Id, review.Id, default));
    }
}
