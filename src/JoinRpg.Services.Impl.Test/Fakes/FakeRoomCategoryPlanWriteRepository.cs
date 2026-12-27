using JoinRpg.Data.Interfaces.Accommodation;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.Accommodation;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.Services.Impl.Test.Fakes;

/// <summary>
/// Write-репозиторий агрегата поселения (ADR018) поверх <see cref="MockedProject"/>: отдаёт
/// трекаемые EF-сущности комнат (и групп жильцов, если операция их запросила) вместе с
/// согласованным доменным снимком
/// <see cref="RoomCategoryPlan"/>, собранным из того же мока.
/// </summary>
internal sealed class FakeRoomCategoryPlanWriteRepository(MockedProject mock) : IRoomCategoryPlanWriteRepository
{
    public Task<IRoomCategoryPlanUpdateHandle> LoadPlanForUpdate(
        ProjectInfo projectInfo,
        RoomCategoryIdentification categoryId,
        RoomCategoryPlanTracking tracking)
    {
        // Фильтр по проекту повторяет боевой запрос: категорию чужого проекта не найти.
        var category = mock.RoomCategories.SingleOrDefault(
                c => c.Id == categoryId.RoomCategoryId && c.ProjectId == categoryId.ProjectId.Value)
            ?? throw new JoinRpgEntityNotFoundException(categoryId.RoomCategoryId, "room category");

        return Task.FromResult<IRoomCategoryPlanUpdateHandle>(new Handle(mock, projectInfo, category, tracking));
    }

    public Task<IRoomCategoryPlanUpdateHandle> LoadPlanForRoomUpdate(
        ProjectInfo projectInfo,
        AccommodationRoomIdentification roomId,
        RoomCategoryPlanTracking tracking)
    {
        // Фильтр по проекту здесь существен: он закрывает дефект 2 ADR018.
        var room = mock.Rooms.SingleOrDefault(
                r => r.Id == roomId.RoomId && r.ProjectId == roomId.ProjectId.Value)
            ?? throw new AccommodationRoomNotFoundException(roomId);

        return LoadPlanForUpdate(
            projectInfo,
            new RoomCategoryIdentification(roomId.ProjectId, room.RoomCategoryId),
            tracking);
    }

    public Task<IRoomCategoryPlanUpdateHandle> LoadPlanForGroupUpdate(
        ProjectInfo projectInfo,
        AccommodationRequestIdentification groupId)
    {
        // Фильтр по проекту повторяет боевой запрос: группу чужого проекта не найти.
        var group = mock.AccommodationRequests.SingleOrDefault(
                g => g.Id == groupId.AccommodationRequestId && g.ProjectId == groupId.ProjectId.Value)
            ?? throw new AccommodationGroupNotFoundException(groupId);

        // Как и в бою: корень агрегата назван через группу — трекаемые группы нужны всегда.
        return LoadPlanForUpdate(
            projectInfo,
            new RoomCategoryIdentification(groupId.ProjectId, mock.GetGroupType(group).RoomCategoryId),
            RoomCategoryPlanTracking.WithGroups);
    }

    private sealed class Handle : IRoomCategoryPlanUpdateHandle
    {
        private readonly MockedProject mock;

        public Handle(
            MockedProject mock,
            ProjectInfo projectInfo,
            ProjectRoomCategory category,
            RoomCategoryPlanTracking tracking)
        {
            this.mock = mock;
            Category = category;

            // Снимок метаданных приходит снаружи, как и в бою: конструктор плана требует ровно
            // того же экземпляра типов (ADR018, §3).
            ProjectInfo = projectInfo;

            var projectId = ProjectInfo.ProjectId;
            var categoryId = new RoomCategoryIdentification(projectId, category.Id);

            Rooms = mock.Rooms
                .Where(room => room.RoomCategoryId == category.Id)
                .ToDictionary(room => new AccommodationRoomIdentification(projectId, room.Id));

            // Группа покупает тип, в пул она попадает через категорию своего типа (ADR020).
            var groups = mock.AccommodationRequests
                .Where(group => mock.GetGroupType(group).RoomCategoryId == category.Id)
                .ToArray();

            // Трекаемыми группы отдаются только по запросу операции — ровно как в бою, где за
            // ними делается отдельный запрос. Так тест ловит забытый WithGroups.
            TrackedGroups = tracking == RoomCategoryPlanTracking.WithGroups
                ? groups.ToDictionary(group => new AccommodationRequestIdentification(projectId, group.Id))
                : null;

            Plan = BuildPlan(mock, categoryId, ProjectInfo, Rooms.Values, groups);
        }

        public ProjectInfo ProjectInfo { get; }

        public RoomCategoryPlan Plan { get; }

        public ProjectRoomCategory Category { get; }

        public IReadOnlyDictionary<AccommodationRoomIdentification, ProjectAccommodation> Rooms { get; }

        private IReadOnlyDictionary<AccommodationRequestIdentification, AccommodationRequest>? TrackedGroups { get; }

        public IReadOnlyDictionary<AccommodationRequestIdentification, AccommodationRequest> Groups
            => TrackedGroups ?? throw new InvalidOperationException(
                "Операция не запрашивала трекаемые группы жильцов: нужен RoomCategoryPlanTracking.WithGroups");

        /// <summary>Всё, что сервис добавил в контекст, в порядке добавления.</summary>
        public List<object> Added { get; } = [];

        /// <summary>Всё, что сервис удалил из контекста, в порядке удаления.</summary>
        public List<object> Removed { get; } = [];

        public void Add(object entity)
        {
            Added.Add(entity);
            if (entity is ProjectAccommodation room)
            {
                mock.Rooms.Add(room);
            }
        }

        public void Remove(object entity)
        {
            Removed.Add(entity);
            if (entity is ProjectAccommodation room)
            {
                _ = mock.Rooms.Remove(room);
                _ = room.RoomCategory.Rooms.Remove(room);
            }
        }

        private static RoomCategoryPlan BuildPlan(
            MockedProject mock,
            RoomCategoryIdentification categoryId,
            ProjectInfo projectInfo,
            IEnumerable<ProjectAccommodation> rooms,
            IEnumerable<AccommodationRequest> groups)
        {
            var projectId = categoryId.ProjectId;

            var groupInfos = groups
                .Select(group => new AccommodationGroupInfo(
                    new AccommodationRequestIdentification(projectId, group.Id),
                    new AccommodationTypeIdentification(projectId, group.AccommodationTypeId),
                    group.AccommodationId is int roomId
                        ? new AccommodationRoomIdentification(projectId, roomId)
                        : null,
                    [.. mock.GetGroupClaims(group).Select(claim => new ClaimIdentification(projectId, claim.ClaimId))]))
                .ToArray();

            var groupsByRoom = groupInfos
                .Where(group => group.RoomId is not null)
                .ToLookup(group => group.RoomId!);

            var roomInfos = rooms
                .Select(room =>
                {
                    var roomId = new AccommodationRoomIdentification(projectId, room.Id);
                    return new RoomInfo(roomId, room.Name, [.. groupsByRoom[roomId]]);
                })
                .ToArray();

            // Типы берутся из метаданных, а не пересобираются: конструктор плана проверяет
            // ссылочное равенство (ADR018, §3).
            var types = projectInfo.AccommodationSettings.GetTypesOfCategory(categoryId);

            return new RoomCategoryPlan(categoryId, projectInfo, types, roomInfos, groupInfos);
        }
    }
}
