using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Кто может менять поле — одна настройка вместо двух флагов (ADR037 §6, релиз «Заменить»).
/// </summary>
/// <remarks>
/// Модель о <c>CanPlayerEdit</c> и <c>ShowOnUnApprovedClaims</c> больше не знает, но сами колонки остаются:
/// миграция выполняется до выкатки новых подов, а EF6 перечисляет в запросах все колонки модели, и без них
/// старый код упал бы на всех страницах проектов. Удалит их отдельная миграция (ADR037, PR 7), когда этот
/// релиз будет стоять на проде и откатывать его не соберутся.
/// </remarks>
public partial class AddProjectFieldEditAccess : DbMigration
{
    public override void Up()
    {
        // Умолчание нужно и старому коду: он вставляет поля, не зная о новой колонке.
        AddColumn("dbo.ProjectFields", "EditAccess", c => c.Int(nullable: false, defaultValue: 0));

        // 0 — MasterOnly, 1 — PlayerAfterApproval, 2 — Player.
        Sql(@"
            UPDATE dbo.ProjectFields
            SET EditAccess = CASE WHEN CanPlayerEdit = 0 THEN 0 WHEN ShowOnUnApprovedClaims = 1 THEN 2 ELSE 1 END");

        // Скаффолдер сгенерировал здесь DropColumn. Умолчание нужно, чтобы новый код мог вставлять поля без этих
        // колонок. Прежнее ограничение DEFAULT (у ShowOnUnApprovedClaims оно есть) EF6 снимает сам.
        AlterColumn("dbo.ProjectFields", "CanPlayerEdit", c => c.Boolean(nullable: false, defaultValue: false));
        AlterColumn("dbo.ProjectFields", "ShowOnUnApprovedClaims", c => c.Boolean(nullable: false, defaultValue: false));
    }

    public override void Down()
    {
        // Колонки на месте, но их значения застыли на момент Up() — пересчитываем по актуальной настройке.
        // ReadOnly (3) флагами невыразимо и превращается в «только мастер».
        Sql(@"
            UPDATE dbo.ProjectFields
            SET CanPlayerEdit = CASE WHEN EditAccess IN (1, 2) THEN 1 ELSE 0 END,
                ShowOnUnApprovedClaims = CASE WHEN EditAccess = 2 THEN 1 ELSE 0 END");

        DropColumn("dbo.ProjectFields", "EditAccess");
    }
}
