namespace JoinRpg.Dal.Impl.Migrations;

using System.Data.Entity.Migrations;

/// <summary>
/// Снимает с персонажей ссылку ApprovedClaimId, если она указывает на неутверждённую заявку
/// (статус не Approved и не CheckedIn). Такие ссылки оставляло автоотклонение прочих заявок игрока
/// при утверждении в проекте «строго один персонаж», и страница персонажа падала на инварианте
/// CharacterInfo (#6074). Модель не меняется.
/// </summary>
/// <remarks>
/// 2 и 7 — значения ClaimStatus.Approved и ClaimStatus.CheckedIn. Откатывать нечего: прежние
/// ссылки битые, восстанавливать их незачем.
/// </remarks>
public partial class ClearStaleApprovedClaimLinks : DbMigration
{
    public override void Up()
    {
        Sql("""
            UPDATE ch
            SET ApprovedClaimId = NULL
            FROM dbo.Characters ch
            JOIN dbo.Claims c ON c.ClaimId = ch.ApprovedClaimId
            WHERE c.ClaimStatus NOT IN (2, 7)
            """);
    }

    public override void Down()
    {
    }
}
