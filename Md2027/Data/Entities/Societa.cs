using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Md2027.Data.Entities;

[Table("Societa")]
public class Societa
{
    [Key]
    public int Id { get; set; }

    public int IdComitato { get; set; }

    [Required]
    [MaxLength(50)]
    public string Codice { get; set; } = "";

    [Required]
    [MaxLength(255)]
    public string RagioneSociale { get; set; } = "";

    [Required]
    [MaxLength(20)]
    public string SocietaId { get; set; } = "";

    public bool? AffiliazioneValida { get; set; } = true;

    [MaxLength(50)]
    public string? NumeroIscrizioneConi { get; set; }

    [MaxLength(50)]
    public string? DataIscrizioneConi { get; set; }

    [MaxLength(50)]
    public string? CodiceSocietaConi { get; set; }

    [MaxLength(50)]
    public string? PartitaIva { get; set; }

    [MaxLength(50)]
    public string? CodiceFiscale { get; set; }

    [MaxLength(50)]
    public string? DataRegStatutoAde { get; set; }

    [MaxLength(50)]
    public string? NumRegStatutoAde { get; set; }

    [MaxLength(50)]
    public string? DataRegAttoCostitutivoAde { get; set; }

    [MaxLength(50)]
    public string? NumRegAttoCostitutivoAde { get; set; }

    [MaxLength(50)]
    public string? RegAttoCostitutivoAde { get; set; }

    [MaxLength(50)]
    public string? IscrizioneRegistroConi { get; set; }

    public ICollection<Tessera> Tessere { get; set; } = new List<Tessera>();
}
