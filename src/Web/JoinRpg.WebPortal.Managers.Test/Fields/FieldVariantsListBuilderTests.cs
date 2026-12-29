using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Fields;

namespace JoinRpg.WebPortal.Managers.Test.Fields;

public class FieldVariantsListBuilderTests
{
    private readonly MockedProject _mock = new();

    [Fact]
    public void FieldWithoutValues_NoList()
        => _mock.AddField(f => f.FieldType = ProjectFieldType.String).ToValuesListModel().ShouldBeNull();

    [Fact]
    public void Dropdown_ListsVariantsInOrder()
    {
        var field = _mock.AddField(f =>
        {
            f.FieldType = ProjectFieldType.Dropdown;
            f.CanPlayerView = true;
            f.EditAccess = ProjectFieldEditAccess.PlayerAfterApproval;
            f.ValuesOrdering = "";
            f.DropdownValues =
            [
                Variant(1, "Эльф", playerSelectable: true, price: 0),
                Variant(2, "Дракон", playerSelectable: false, price: 300),
            ];
        });

        var model = field.ToValuesListModel().ShouldNotBeNull();

        model.FieldId.ShouldBe(field.Id);
        model.Items.Select(i => i.Label).ShouldBe(["Эльф", "Дракон"]);
        model.Items[0].VariantId.ShouldBe(new ProjectFieldVariantIdentification(field.Id, 1));
        model.Items[0].MasterRestricted.ShouldBeFalse();
        model.Items[1].MasterRestricted.ShouldBeTrue();
        model.Items[1].Price.ShouldBe(300);
        model.SupportsMassAdding.ShouldBeTrue();
        model.IsTimeSlot.ShouldBeFalse();
        model.TimeSlotMassAdd.ShouldBeNull();
        // Остров пререндерится: runtime-тип коллекции должен резолвиться на клиенте
        model.Items.GetType().ShouldBe(typeof(List<Web.ProjectMasterTools.Fields.FieldVariantListItemViewModel>));
    }

    [Fact]
    public void TimeSlot_HasMassAddForThisField()
    {
        var field = _mock.AddField(f => f.FieldType = ProjectFieldType.ScheduleTimeSlotField);

        var model = field.ToValuesListModel().ShouldNotBeNull();

        model.IsTimeSlot.ShouldBeTrue();
        model.TimeSlotMassAdd.ShouldNotBeNull().FieldId.ShouldBe(field.Id);
    }

    private ProjectFieldDropdownValue Variant(int id, string label, bool playerSelectable, int price)
        => new()
        {
            ProjectFieldDropdownValueId = id,
            Label = label,
            IsActive = true,
            PlayerSelectable = playerSelectable,
            Price = price,
            ProjectId = _mock.Project.ProjectId,
            Project = _mock.Project,
        };
}
