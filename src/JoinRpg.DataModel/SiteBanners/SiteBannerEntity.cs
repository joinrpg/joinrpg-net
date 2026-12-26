using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.DataModel;

/// <summary>
/// Объявление администрации на всех страницах сайта (ADR034). Показывается последняя запись,
/// если она не снята.
/// </summary>
[Table("SiteBanners")]
public class SiteBannerEntity
{
    [Key]
    public int SiteBannerId { get; set; }

    /// <summary>
    /// Markdown. Обычная строка, а не <see cref="MarkdownDbValue"/>: у того колонка без предела длины.
    /// </summary>
    [Required, MaxLength(SiteBannerInfo.MaxTextLength)]
    public string Text { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    public int CreatedById { get; set; }

    [ForeignKey(nameof(CreatedById))]
    public virtual User CreatedBy { get; set; }

    /// <summary>Когда сняли с показа, UTC. <c>null</c> — не снимали.</summary>
    public DateTime? WithdrawnAt { get; set; }
}
