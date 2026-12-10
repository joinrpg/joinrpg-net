using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.Users;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

/// <summary>Названия взяты из полей на проде (#6369).</summary>
public class FieldNameSensitiveDataClassifierTest
{
    private static FieldNameSensitiveData Classify(string name) => FieldNameSensitiveDataClassifier.Classify(name);

    [Theory]
    [InlineData("ФИО")]
    [InlineData("ФИО игрока")]
    [InlineData("Ф.И.О.")]
    [InlineData("Фамилия, имя, отчество")]
    [InlineData("Имя игрока")]
    [InlineData("Ник/имя игрока")]
    [InlineData("Реальное имя")]
    public void RealName(string name) => Classify(name).ProfileDuplicates.ShouldContain(UserProfileItemType.RealName);

    [Theory]
    [InlineData("Паспортные данные")]
    [InlineData("Серия и номер паспорта")]
    public void Passport(string name) => Classify(name).ProfileDuplicates.ShouldContain(UserProfileItemType.Passport);

    [Theory]
    [InlineData("Адрес прописки")]
    [InlineData("Адрес регистрации по месту жительства")]
    public void RegistrationAddress(string name) => Classify(name).ProfileDuplicates.ShouldContain(UserProfileItemType.RegistrationAddress);

    [Theory]
    [InlineData("Дата рождения")]
    [InlineData("Год рождения")]
    [InlineData("Возраст игрока")]
    [InlineData("Ваш возраст")]
    public void BirthDate(string name) => Classify(name).ProfileDuplicates.ShouldContain(UserProfileItemType.BirthDate);

    [Theory]
    [InlineData("Номер телефона", UserProfileItemType.Phone)]
    [InlineData("Ссылка на ВК", UserProfileItemType.Vkontakte)]
    [InlineData("Профиль ВКонтакте", UserProfileItemType.Vkontakte)]
    [InlineData("Профиль в контакте", UserProfileItemType.Vkontakte)]
    [InlineData("Ваш телеграм", UserProfileItemType.Telegram)]
    [InlineData("Телефон для связи с командой мастеров", UserProfileItemType.Phone)]
    [InlineData("Ник в Telegram", UserProfileItemType.Telegram)]
    [InlineData("Твой вк или тг", UserProfileItemType.Telegram)]
    public void Contact(string name, UserProfileItemType expected) => Classify(name).ProfileDuplicates.ShouldContain(expected);

    [Theory]
    [InlineData("Контакты")]
    [InlineData("Контактные данные")]
    [InlineData("Предпочтительный способ связи")]
    public void GenericContacts_AllContactTypes(string name)
        => Classify(name).ProfileDuplicates.ShouldBe(
            [UserProfileItemType.Telegram, UserProfileItemType.Vkontakte, UserProfileItemType.Phone], ignoreOrder: true);

    [Theory]
    [InlineData("Возраст персонажа")]
    [InlineData("ФИО персонажа")]
    [InlineData("Фамилия персонажа")]
    [InlineData("Дата рождения персонажа")]
    [InlineData("Истинное имя")]
    [InlineData("Имя персонажа")]
    [InlineData("Описание персонажа")]
    [InlineData("Возраст")]
    [InlineData("Имя")]
    [InlineData("Экстренный контакт")]
    [InlineData("Телефон для экстренной связи")]
    [InlineData("Контакты на случай ЧП")]
    [InlineData("Уровень контактности")]
    [InlineData("Фракция и раса")]
    [InlineData("Фамилиар без хозяина")]
    [InlineData("Контакт для экстренной связи: ФИО")]
    [InlineData("Телефон родителей / законного представителя")]
    [InlineData("Дата рождения ребёнка")]
    [InlineData("Имена игроков команды")]
    [InlineData("Носите ли вы контактные линзы?")]
    [InlineData("Подписались на телеграм-канал?")]
    public void NotProfile(string name) => Classify(name).ProfileDuplicates.ShouldBeEmpty();

    [Theory]
    [InlineData("Медицинские противопоказания")]
    [InlineData("Противопоказания")]
    [InlineData("Медицинские противопоказания и аллергии")]
    [InlineData("Аллергии и медицинские противопоказания")]
    [InlineData("Хронические заболевания")]
    [InlineData("Состояние здоровья")]
    [InlineData("Диагноз")]
    [InlineData("Номер полиса ОМС")]
    [InlineData("Группа крови")]
    [InlineData("Психологические противопоказания")]
    [InlineData("Медицина")]
    [InlineData("Травмы, аллергии, противопоказания")]
    [InlineData("Хронические заболевания, аллергии, фобии ребенка")]
    [InlineData("Непереносимость лекарственных препаратов")]
    public void Medical(string name) => Classify(name).Medical.ShouldBeTrue();

    [Theory]
    [InlineData("Аллергии")]
    [InlineData("Пищевые аллергии")]
    [InlineData("Пищевые противопоказания")]
    [InlineData("Питание")]
    [InlineData("Я хочу вегетарианское питание")]
    [InlineData("Статус крови")]
    [InlineData("Колдомедицина")]
    [InlineData("Некромедицина")]
    [InlineData("Медик")]
    [InlineData("Болезненные темы персонажа")]
    [InlineData("Психологические триггеры")]
    [InlineData("Здоровье персонажа")]
    [InlineData("Болезни персонажа")]
    [InlineData("Навык: медицина")]
    [InlineData("Есть ли у вас медицинское образование?")]
    [InlineData("Лекарственные травы")]
    public void NotMedical(string name) => Classify(name).Medical.ShouldBeFalse();

    [Theory]
    [InlineData("Я даю согласие на обработку моих персональных данных")]
    [InlineData("Согласен на обработку персональных данных")]
    public void PersonalDataConsent(string name) => Classify(name).PersonalDataConsent.ShouldBeTrue();

    [Theory]
    [InlineData("Во что вы хотите играть?")]
    [InlineData("Квента")]
    [InlineData("Город")]
    [InlineData("")]
    public void Neutral_IsEmpty(string name) => Classify(name).IsEmpty.ShouldBeTrue();
}
