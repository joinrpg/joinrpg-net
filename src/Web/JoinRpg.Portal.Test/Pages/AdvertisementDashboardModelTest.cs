using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.Advertisement;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Portal.Pages.Admin;

namespace JoinRpg.Portal.Test.Pages;

public class AdvertisementDashboardModelTest
{
    [Fact]
    public async Task Channels_RuntimeTypeIsResolvableOnWasmClient()
    {
        // Грид каналов — WebAssemblyPrerendered-остров: Blazor записывает в параметры
        // runtime-тип значения, и компиляторный <>z__ReadOnlyArray от коллекционного
        // выражения [..] на клиенте не резолвится — остров падает с ошибкой
        // «The parameter 'Model' ... could not be found»
        var model = new AdvertisementDashboardModel(new FakePostingChannelRepository(), new FakeScheduleRepository());

        await model.OnGetAsync();

        model.Channels.GetType().ShouldBe(typeof(List<PostingChannelInfo>));
    }

    private sealed class FakePostingChannelRepository : IPostingChannelRepository
    {
        public Task<PostingChannelInfo?> GetChannel(PostingChannelIdentification channelId)
            => Task.FromResult<PostingChannelInfo?>(null);

        public Task<IReadOnlyCollection<PostingChannelInfo>> GetAllChannels()
            => Task.FromResult<IReadOnlyCollection<PostingChannelInfo>>(
                new List<PostingChannelInfo>
                {
                    new(
                        new PostingChannelIdentification(1),
                        "Канал",
                        BoundProjectId: null,
                        new TelegramChannelSettings(new TelegramChatId(-100111)),
                        IsActive: true),
                });
    }

    private sealed class FakeScheduleRepository : IAdvertisementScheduleRepository
    {
        public Task<IReadOnlyCollection<AdvertisementScheduleInfo>> GetActiveSchedules()
            => Task.FromResult<IReadOnlyCollection<AdvertisementScheduleInfo>>([]);

        public Task<IReadOnlyCollection<AdvertisementScheduleInfo>> GetAllSchedules()
            => Task.FromResult<IReadOnlyCollection<AdvertisementScheduleInfo>>([]);
    }
}
