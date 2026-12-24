using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Md2027.Migrations
{
    /// <inheritdoc />
    public partial class AddTesseratiEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Discipline",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdAttivita = table.Column<int>(type: "int", nullable: false),
                    Codice = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Descrizione = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Discipline", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Persone",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Cognome = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    DataNascita = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CodiceFiscale = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IdComuneResidenza = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Persone", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Societa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdComitato = table.Column<int>(type: "int", nullable: false),
                    Codice = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RagioneSociale = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    SocietaId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AffiliazioneValida = table.Column<bool>(type: "bit", nullable: true),
                    NumeroIscrizioneConi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DataIscrizioneConi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CodiceSocietaConi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PartitaIva = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CodiceFiscale = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DataRegStatutoAde = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NumRegStatutoAde = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DataRegAttoCostitutivoAde = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    NumRegAttoCostitutivoAde = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RegAttoCostitutivoAde = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IscrizioneRegistroConi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Societa", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stagioni",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Stagione = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stagioni", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tessere",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdPersona = table.Column<int>(type: "int", nullable: false),
                    IdStagione = table.Column<int>(type: "int", nullable: false),
                    NumeroTessera = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    TipoTessera = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                    DataTessera = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdDisciplina = table.Column<int>(type: "int", nullable: true),
                    IdSocieta = table.Column<int>(type: "int", nullable: false),
                    TesseratoId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ProdottoId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tessere", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tessere_Discipline_IdDisciplina",
                        column: x => x.IdDisciplina,
                        principalTable: "Discipline",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Tessere_Persone_IdPersona",
                        column: x => x.IdPersona,
                        principalTable: "Persone",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Tessere_Societa_IdSocieta",
                        column: x => x.IdSocieta,
                        principalTable: "Societa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Tessere_Stagioni_IdStagione",
                        column: x => x.IdStagione,
                        principalTable: "Stagioni",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TesseratiPerSquadra",
                columns: table => new
                {
                    IdStagione = table.Column<int>(type: "int", nullable: false),
                    IdSquadra = table.Column<int>(type: "int", nullable: false),
                    IdTessera = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TesseratiPerSquadra", x => new { x.IdStagione, x.IdSquadra, x.IdTessera });
                    table.ForeignKey(
                        name: "FK_TesseratiPerSquadra_Tessere_IdTessera",
                        column: x => x.IdTessera,
                        principalTable: "Tessere",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Discipline_Codice",
                table: "Discipline",
                column: "Codice",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Persone_CodiceFiscale",
                table: "Persone",
                column: "CodiceFiscale",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Persone_Cognome_Nome",
                table: "Persone",
                columns: new[] { "Cognome", "Nome" });

            migrationBuilder.CreateIndex(
                name: "IX_Societa_Codice_SocietaId",
                table: "Societa",
                columns: new[] { "Codice", "SocietaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Societa_IdComitato",
                table: "Societa",
                column: "IdComitato");

            migrationBuilder.CreateIndex(
                name: "IX_TesseratiPerSquadra_IdSquadra",
                table: "TesseratiPerSquadra",
                column: "IdSquadra");

            migrationBuilder.CreateIndex(
                name: "IX_TesseratiPerSquadra_IdTessera",
                table: "TesseratiPerSquadra",
                column: "IdTessera");

            migrationBuilder.CreateIndex(
                name: "IX_Tessere_IdDisciplina",
                table: "Tessere",
                column: "IdDisciplina");

            migrationBuilder.CreateIndex(
                name: "IX_Tessere_IdPersona",
                table: "Tessere",
                column: "IdPersona");

            migrationBuilder.CreateIndex(
                name: "IX_Tessere_IdSocieta",
                table: "Tessere",
                column: "IdSocieta");

            migrationBuilder.CreateIndex(
                name: "IX_Tessere_IdStagione",
                table: "Tessere",
                column: "IdStagione");

            migrationBuilder.CreateIndex(
                name: "IX_Tessere_NumeroTessera",
                table: "Tessere",
                column: "NumeroTessera",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TesseratiPerSquadra");

            migrationBuilder.DropTable(
                name: "Tessere");

            migrationBuilder.DropTable(
                name: "Discipline");

            migrationBuilder.DropTable(
                name: "Persone");

            migrationBuilder.DropTable(
                name: "Societa");

            migrationBuilder.DropTable(
                name: "Stagioni");
        }
    }
}
