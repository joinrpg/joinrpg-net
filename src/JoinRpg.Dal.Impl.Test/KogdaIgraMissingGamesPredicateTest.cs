using JoinRpg.Dal.Impl.Repositories;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Projects;
using Shouldly;
using Xunit;

namespace JoinRpg.Dal.Impl.Test;

public class KogdaIgraMissingGamesPredicateTest
{
    private static readonly DateTime Now = new DateTime(2025, 6, 1, 12, 0, 0);

    private static KogdaIgraGame GameEndingIn(int days) => new()
    {
        KogdaIgraGameId = 1,
        Active = true,
        End = Now.AddDays(days),
        Name = "Test Game",
    };

    private static KogdaIgraGame GameWithNullEnd() => new()
    {
        KogdaIgraGameId = 2,
        Active = true,
        End = null,
        Name = "Test Game No End",
    };

    private static KogdaIgraGame InactiveGame(int endDaysOffset) => new()
    {
        KogdaIgraGameId = 3,
        Active = false,
        End = Now.AddDays(endDaysOffset),
        Name = "Inactive Game",
    };

    private static Project CreateProject(
        IEnumerable<KogdaIgraGame>? games = null,
        bool active = true,
        bool disableKogdaIgraMapping = false) => new()
        {
            Active = active,
            Details = new ProjectDetails { DisableKogdaIgraMapping = disableKogdaIgraMapping },
            KogdaIgraGames = [.. (games ?? [])],
        };

    // SQL-часть предиката — чистый LINQ без DbFunctions, поэтому компилируется и
    // выполняется in-memory напрямую.
    private static bool SqlPart(Project project)
        => KogdaIgraMissingGamesPredicate.SqlPart(Now).Compile()(project);

    // --- SQL-часть: проект без актуальной КИ-привязки ---

    [Fact]
    public void SqlPart_NoGames_Passes()
        => SqlPart(CreateProject()).ShouldBeTrue();

    [Fact]
    public void SqlPart_FutureGame_DoesNotPass()
        // Привязан к будущей игре — новая привязка не нужна
        => SqlPart(CreateProject([GameEndingIn(30)])).ShouldBeFalse();

    [Fact]
    public void SqlPart_GameEndingToday_DoesNotPass()
        // End == Now: граница, игра «ещё не закончилась»
        => SqlPart(CreateProject([GameEndingIn(0)])).ShouldBeFalse();

    [Fact]
    public void SqlPart_PastGame_Passes()
        // Все игры в прошлом — кандидат; нужность новой привязки решает NeedsBindingAfterGame
        => SqlPart(CreateProject([GameEndingIn(-90)])).ShouldBeTrue();

    [Fact]
    public void SqlPart_OnlyInactiveGame_Passes()
        // Привязка помечена как неактивная — игнорируется, как нет привязки
        => SqlPart(CreateProject([InactiveGame(30)])).ShouldBeTrue();

    [Fact]
    public void SqlPart_GameWithNullEnd_DoesNotPass()
        // End неизвестен — считаем игру ещё не завершённой (как будущую)
        => SqlPart(CreateProject([GameWithNullEnd()])).ShouldBeFalse();

    [Fact]
    public void SqlPart_MixedGames_OnePastOneFuture_DoesNotPass()
        => SqlPart(CreateProject([GameEndingIn(-30), GameEndingIn(30)])).ShouldBeFalse();

    [Fact]
    public void SqlPart_DisableKogdaIgraMapping_DoesNotPass()
        => SqlPart(CreateProject(disableKogdaIgraMapping: true)).ShouldBeFalse();

    [Fact]
    public void SqlPart_InactiveProject_DoesNotPass()
        => SqlPart(CreateProject(active: false)).ShouldBeFalse();

    // --- In-memory часть: зазор между концом последней игры и последней активностью ---

    [Fact]
    public void NeedsBindingAfterGame_GapExactly60Days_False()
    {
        var end = new DateTime(2025, 3, 3, 18, 0, 0);
        KogdaIgraMissingGamesPredicate.NeedsBindingAfterGame(end.AddDays(60), end).ShouldBeFalse();
    }

    [Fact]
    public void NeedsBindingAfterGame_GapJustOver60Days_True()
    {
        var end = new DateTime(2025, 3, 3, 18, 0, 0);
        KogdaIgraMissingGamesPredicate.NeedsBindingAfterGame(end.AddDays(61), end).ShouldBeTrue();
    }

    [Fact]
    public void NeedsBindingAfterGame_TimeOfDayIgnored()
    {
        // Сравнение по датам (как DbFunctions.DiffDays до #6352): 61 календарный день
        // при разнице по времени меньше 61 суток — всё равно true.
        var end = new DateTime(2025, 3, 3, 23, 30, 0);
        var updated = new DateTime(2025, 5, 3, 0, 15, 0);
        KogdaIgraMissingGamesPredicate.NeedsBindingAfterGame(updated, end).ShouldBeTrue();
    }

    [Fact]
    public void NeedsBindingAfterGame_ActivityBeforeEnd_False()
        // Обновляли задолго до конца игры, дальше активности не было
        => KogdaIgraMissingGamesPredicate.NeedsBindingAfterGame(
            new DateTime(2025, 3, 1), new DateTime(2025, 5, 1)).ShouldBeFalse();
}
