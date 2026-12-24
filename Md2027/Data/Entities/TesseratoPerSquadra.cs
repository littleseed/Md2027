using System.ComponentModel.DataAnnotations.Schema;

namespace Md2027.Data.Entities;

[Table("TesseratiPerSquadra")]
public class TesseratoPerSquadra
{
    public int IdStagione { get; set; }

    public int IdSquadra { get; set; }

    public long IdTessera { get; set; }

    [ForeignKey(nameof(IdTessera))]
    public Tessera? Tessera { get; set; }
}
