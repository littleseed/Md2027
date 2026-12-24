using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Md2027.Data.Entities;

[Table("Tessere")]
public class Tessera
{
    [Key]
    public long Id { get; set; }

    public int IdPersona { get; set; }

    public int IdStagione { get; set; }

    [Required]
    [MaxLength(10)]
    public string NumeroTessera { get; set; } = "";

    [MaxLength(2)]
    public string? TipoTessera { get; set; }

    [Required]
    public DateTime DataTessera { get; set; }

    public int? IdDisciplina { get; set; }

    public int IdSocieta { get; set; }

    [MaxLength(20)]
    public string? TesseratoId { get; set; }

    [MaxLength(20)]
    public string? ProdottoId { get; set; }

    [ForeignKey(nameof(IdPersona))]
    public Persona? Persona { get; set; }

    [ForeignKey(nameof(IdStagione))]
    public Stagione? Stagione { get; set; }

    [ForeignKey(nameof(IdDisciplina))]
    public Disciplina? Disciplina { get; set; }

    [ForeignKey(nameof(IdSocieta))]
    public Societa? Societa { get; set; }

    public ICollection<TesseratoPerSquadra> TesseratiPerSquadra { get; set; } = new List<TesseratoPerSquadra>();
}
