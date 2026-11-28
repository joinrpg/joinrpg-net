using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.Advertisement;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Portal.Infrastructure.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace JoinRpg.Portal.Pages.Admin;

[AdminAuthorize]
public class AdvertisementDashboardModel(
    IPostingChannelRepository channelRepository,
    IAdvertisementScheduleRepository scheduleRepository) : PageModel
{
    public IReadOnlyList<PostingChannelInfo> Channels { get; private set; } = null!;
    public IReadOnlyList<AdvertisementScheduleInfo> Schedules { get; private set; } = null!;

    public async Task OnGetAsync()
    {
        // Острова с render-mode WebAssemblyPrerendered получают параметры через сериализацию,
        // и Blazor записывает в них runtime-тип значения — компиляторный <>z__ReadOnlyArray
        // от коллекционного выражения [..] на клиенте не резолвится, поэтому только публичные
        // типы. Для Schedules (грид пока Static) это не обязательно, но снято на будущее.
        Channels = (await channelRepository.GetAllChannels()).ToList();
        Schedules = (await scheduleRepository.GetAllSchedules()).ToList();
    }
}
