using JoinRpg.DomainTypes.Characters;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Test.Characters;

public class CreateCharacterRequestMapperTest
{
    public static IEnumerable<object[]> AllCharacterTypeApiValues =>
        Enum.GetValues<CharacterTypeApi>().Select(v => new object[] { v });

    public static IEnumerable<object[]> AllCharacterVisibilityApiValues =>
        Enum.GetValues<CharacterVisibilityApi>().Select(v => new object[] { v });

    [Theory]
    [MemberData(nameof(AllCharacterTypeApiValues))]
    public void MapCharacterType_AllValues(CharacterTypeApi input)
    {
        Should.NotThrow(() => CreateCharacterRequestMapper.MapCharacterType(input));
    }

    [Theory]
    [MemberData(nameof(AllCharacterVisibilityApiValues))]
    public void MapCharacterVisibility_AllValues(CharacterVisibilityApi input)
    {
        Should.NotThrow(() => CreateCharacterRequestMapper.MapCharacterVisibility(input));
    }

    [Fact]
    public void ToCharacterTypeInfo_PlayerDefault_Success()
    {
        var request = new CreateCharacterRequest { CharacterType = CharacterTypeApi.Player };
        var info = CreateCharacterRequestMapper.ToCharacterTypeInfo(request);
        info.CharacterType.ShouldBe(CharacterType.Player);
        info.IsHot.ShouldBeFalse();
        info.CharacterVisibility.ShouldBe(CharacterVisibility.Public);
    }

    [Fact]
    public void ToCharacterTypeInfo_PlayerHot_Success()
    {
        var request = new CreateCharacterRequest { CharacterType = CharacterTypeApi.Player, IsHot = true };
        var info = CreateCharacterRequestMapper.ToCharacterTypeInfo(request);
        info.CharacterType.ShouldBe(CharacterType.Player);
        info.IsHot.ShouldBeTrue();
    }

    [Fact]
    public void ToCharacterTypeInfo_NonPlayerHot_ThrowsArgumentException()
    {
        var request = new CreateCharacterRequest { CharacterType = CharacterTypeApi.NonPlayer, IsHot = true };
        Should.Throw<ArgumentException>(() => CreateCharacterRequestMapper.ToCharacterTypeInfo(request));
    }

    [Fact]
    public void ToCharacterTypeInfo_Slot_Success()
    {
        var request = new CreateCharacterRequest
        {
            CharacterType = CharacterTypeApi.Slot,
            SlotName = "Тестовый шаблон",
            SlotLimit = 5,
        };
        var info = CreateCharacterRequestMapper.ToCharacterTypeInfo(request);
        info.CharacterType.ShouldBe(CharacterType.Slot);
        info.SlotName.ShouldBe("Тестовый шаблон");
        info.SlotLimit.ShouldBe(5);
    }

    [Fact]
    public void ToCharacterTypeInfo_PlayerWithSlotLimit_ThrowsArgumentException()
    {
        var request = new CreateCharacterRequest { CharacterType = CharacterTypeApi.Player, SlotLimit = 5 };
        Should.Throw<ArgumentException>(() => CreateCharacterRequestMapper.ToCharacterTypeInfo(request));
    }

    [Fact]
    public void ToCharacterTypeInfo_PlayerWithSlotName_ThrowsArgumentException()
    {
        var request = new CreateCharacterRequest { CharacterType = CharacterTypeApi.Player, SlotName = "имя" };
        Should.Throw<ArgumentException>(() => CreateCharacterRequestMapper.ToCharacterTypeInfo(request));
    }

    /// <summary>Клиенты, которые про поле не знают, создают персонажей, открытых для заявок, — как раньше.</summary>
    [Fact]
    public void ToCharacterTypeInfo_IsAcceptingClaims_TrueByDefault()
        => CreateCharacterRequestMapper.ToCharacterTypeInfo(new CreateCharacterRequest()).IsAcceptingClaims.ShouldBeTrue();

    [Fact]
    public void ToCharacterTypeInfo_ClosedForClaims_Mapped()
        => CreateCharacterRequestMapper.ToCharacterTypeInfo(new CreateCharacterRequest { IsAcceptingClaims = false })
            .IsAcceptingClaims.ShouldBeFalse();

    [Fact]
    public void ToCharacterTypeInfo_HotButClosedForClaims_ThrowsArgumentException()
    {
        var request = new CreateCharacterRequest { IsHot = true, IsAcceptingClaims = false };
        Should.Throw<ArgumentException>(() => CreateCharacterRequestMapper.ToCharacterTypeInfo(request));
    }

    /// <summary>Что клиент прочитал, то он и передаёт при создании копии: туда и обратно значение то же.</summary>
    [Theory]
    [MemberData(nameof(AllCharacterTypeApiValues))]
    public void CharacterType_RoundTrips(CharacterTypeApi value)
        => ApiInfoBuilder.ToApiCharacterType(CreateCharacterRequestMapper.MapCharacterType(value)).ShouldBe(value);

    [Theory]
    [MemberData(nameof(AllCharacterVisibilityApiValues))]
    public void CharacterVisibility_RoundTrips(CharacterVisibilityApi value)
        => ApiInfoBuilder.ToApiCharacterVisibility(CreateCharacterRequestMapper.MapCharacterVisibility(value)).ShouldBe(value);

    [Theory]
    [MemberData(nameof(AllCharacterVisibilityApiValues))]
    public void ToCharacterTypeInfo_AllVisibilities_Mapped(CharacterVisibilityApi visibilityApi)
    {
        var request = new CreateCharacterRequest { CharacterVisibility = visibilityApi };
        Should.NotThrow(() => CreateCharacterRequestMapper.ToCharacterTypeInfo(request));
    }
}
