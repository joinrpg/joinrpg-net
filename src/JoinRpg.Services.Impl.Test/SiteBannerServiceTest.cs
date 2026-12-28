using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test;

/// <summary>
/// Баннеры сайта (ADR034): управляет только администратор, менять можно только текущий.
/// </summary>
public class SiteBannerServiceTest
{
    private const int AdminId = 7;

    private readonly FakeSiteBannerWriteRepository banners = new();
    private readonly FakeUnitOfWork unitOfWork;

    public SiteBannerServiceTest() => unitOfWork = new FakeUnitOfWork(new MockedProject()) { SiteBanners = banners };

    private SiteBannerService CreateService(bool isAdmin = true) => new(
        unitOfWork, new FakeCurrentUserAccessor(AdminId, isAdmin), TimeProvider.System, NullLogger<SiteBannerService>.Instance);

    [Fact]
    public async Task Publish_SavesTrimmedTextAndAuthor()
    {
        await CreateService().Publish("  Работы ночью \n", mastersOnly: false);

        var banner = banners.Items.ShouldHaveSingleItem();
        banner.MastersOnly.ShouldBeFalse();
        banner.Text.ShouldBe("Работы ночью");
        banner.CreatedById.ShouldBe(AdminId);
        banner.WithdrawnAt.ShouldBeNull();
        banner.CreatedAt.ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        banner.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task ChangeText_KeepsId_SoDismissalSurvives()
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Опечтка" });

        await CreateService().ChangeText(new SiteBannerIdentification(5), "Опечатка");

        var banner = banners.Items.ShouldHaveSingleItem();
        banner.SiteBannerId.ShouldBe(5);
        banner.Text.ShouldBe("Опечатка");
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Withdraw_MarksCurrent()
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Текст" });

        await CreateService().Withdraw(new SiteBannerIdentification(5));

        banners.Items.ShouldHaveSingleItem().WithdrawnAt.ShouldNotBeNull();
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task ReplacedBanner_CantBeChangedOrWithdrawn()
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Старый" });
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 6, Text = "Новый" });

        await ShouldRefuse(new SiteBannerIdentification(5));
    }

    [Fact]
    public async Task WithdrawnBanner_CantBeChangedOrWithdrawn()
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Старый" });
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 6, Text = "Снятый", WithdrawnAt = DateTime.UtcNow });

        await ShouldRefuse(new SiteBannerIdentification(6));
        // Снятие последнего не делает текущим предыдущий
        await ShouldRefuse(new SiteBannerIdentification(5));
    }

    [Fact]
    public async Task PublishForMasters_KeepsEveryoneBannerCurrent()
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Общий" });
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 6, Text = "Старый для мастеров", MastersOnly = true });

        await CreateService().Publish("Для мастеров", mastersOnly: true);
        var published = banners.Items[^1];
        published.MastersOnly.ShouldBeTrue();
        published.SiteBannerId = 7; // id выдаёт база

        // Заменён только баннер той же аудитории
        await Should.ThrowAsync<SiteBannerNotCurrentException>(() => CreateService().Withdraw(new SiteBannerIdentification(6)));
        await CreateService().ChangeText(new SiteBannerIdentification(5), "Общий новый");
        await CreateService().Withdraw(new SiteBannerIdentification(7));

        banners.Items[0].Text.ShouldBe("Общий новый");
        banners.Items[0].WithdrawnAt.ShouldBeNull();
        published.WithdrawnAt.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public async Task EmptyText_Refused(string text) => await ShouldRefuseText(text);

    [Fact]
    public async Task TooLongText_Refused() => await ShouldRefuseText(new string('я', SiteBannerInfo.MaxTextLength + 1));

    private async Task ShouldRefuseText(string text)
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Текст" });

        await Should.ThrowAsync<ArgumentException>(() => CreateService().Publish(text, mastersOnly: false));
        await Should.ThrowAsync<ArgumentException>(() => CreateService().ChangeText(new SiteBannerIdentification(5), text));

        banners.Items.ShouldHaveSingleItem().Text.ShouldBe("Текст");
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task NotAdmin_CantDoAnything()
    {
        banners.Items.Add(new SiteBannerEntity { SiteBannerId = 5, Text = "Текст" });
        var service = CreateService(isAdmin: false);

        await Should.ThrowAsync<MustBeAdminException>(() => service.Publish("Текст", mastersOnly: false));
        await Should.ThrowAsync<MustBeAdminException>(() => service.ChangeText(new SiteBannerIdentification(5), "Текст"));
        await Should.ThrowAsync<MustBeAdminException>(() => service.Withdraw(new SiteBannerIdentification(5)));
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private async Task ShouldRefuse(SiteBannerIdentification bannerId)
    {
        await Should.ThrowAsync<SiteBannerNotCurrentException>(() => CreateService().ChangeText(bannerId, "Текст"));
        await Should.ThrowAsync<SiteBannerNotCurrentException>(() => CreateService().Withdraw(bannerId));
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private sealed class FakeSiteBannerWriteRepository : ISiteBannerWriteRepository
    {
        public List<SiteBannerEntity> Items { get; } = [];

        public Task<SiteBannerEntity?> LoadLast(bool mastersOnly)
            => Task.FromResult(Items.Where(b => b.MastersOnly == mastersOnly).MaxBy(b => b.SiteBannerId));

        public void Add(SiteBannerEntity banner) => Items.Add(banner);
    }
}
