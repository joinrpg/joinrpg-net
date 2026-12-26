namespace JoinRpg.Dal.Impl.Migrations;

using System.Data.Entity.Migrations;

/// <summary>
/// Убирает из JsonData четырёх заявок ключи полей, которых уже нет в ProjectFields. Из-за такого ключа
/// сетка ролей и страница персонажа отвечали 500 (#5142). Модель не меняется.
/// </summary>
/// <remarks>
/// Это все такие ключи в прод-базе на 2026-12-26, значение у каждого — null, данные не теряются.
/// Новые не появятся: пустые значения больше не сохраняются, а поле с непустым значением физически
/// не удаляется. Миграция, а не разовый скрипт, — чтобы правка пережила восстановление базы из старого
/// бэкапа. На остальных базах условия не выполнятся, и ничего не изменится. Откатывать нечего.
/// </remarks>
public partial class RemoveDeletedFieldKeysFromClaims : DbMigration
{
    public override void Up()
    {
        Sql("""
            UPDATE c
            SET JsonData = REPLACE(c.JsonData, k.JsonKey, '')
            FROM dbo.Claims c
            JOIN (VALUES
                (10, 868, 43, '"43":null,'),
                (66, 2988, 453, '"453":null,'),
                (81, 3239, 541, '"541":null,'),
                (81, 3265, 541, '"541":null,')
            ) k (ProjectId, ClaimId, ProjectFieldId, JsonKey)
                ON k.ProjectId = c.ProjectId AND k.ClaimId = c.ClaimId
            WHERE CHARINDEX(k.JsonKey, c.JsonData) > 0
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.ProjectFields f
                  WHERE f.ProjectId = k.ProjectId AND f.ProjectFieldId = k.ProjectFieldId)
            """);
    }

    public override void Down()
    {
    }
}
