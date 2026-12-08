using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BracketForge.Web.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bf_matches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Round = table.Column<int>(type: "integer", nullable: false),
                    MatchNumber = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ParticipantAId = table.Column<Guid>(type: "uuid", nullable: true),
                    ParticipantBId = table.Column<Guid>(type: "uuid", nullable: true),
                    ScoreA = table.Column<int>(type: "integer", nullable: true),
                    ScoreB = table.Column<int>(type: "integer", nullable: true),
                    WinnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    NextMatchId = table.Column<Guid>(type: "uuid", nullable: true),
                    NextMatchSlot = table.Column<int>(type: "integer", nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bf_matches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bf_matches_bf_matches_NextMatchId",
                        column: x => x.NextMatchId,
                        principalTable: "bf_matches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "bf_participants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Seed = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Tag = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bf_participants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "bf_tournaments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    GameOrSport = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ParticipantCount = table.Column<int>(type: "integer", nullable: false),
                    BracketSlots = table.Column<int>(type: "integer", nullable: false),
                    TotalRounds = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    ChampionParticipantId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bf_tournaments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bf_tournaments_bf_participants_ChampionParticipantId",
                        column: x => x.ChampionParticipantId,
                        principalTable: "bf_participants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_bf_matches_NextMatchId",
                table: "bf_matches",
                column: "NextMatchId");

            migrationBuilder.CreateIndex(
                name: "IX_bf_matches_ParticipantAId",
                table: "bf_matches",
                column: "ParticipantAId");

            migrationBuilder.CreateIndex(
                name: "IX_bf_matches_ParticipantBId",
                table: "bf_matches",
                column: "ParticipantBId");

            migrationBuilder.CreateIndex(
                name: "IX_bf_matches_TournamentId_Round_MatchNumber",
                table: "bf_matches",
                columns: new[] { "TournamentId", "Round", "MatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bf_matches_WinnerId",
                table: "bf_matches",
                column: "WinnerId");

            migrationBuilder.CreateIndex(
                name: "IX_bf_participants_TournamentId_Seed",
                table: "bf_participants",
                columns: new[] { "TournamentId", "Seed" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_bf_tournaments_ChampionParticipantId",
                table: "bf_tournaments",
                column: "ChampionParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_bf_tournaments_CreatedAtUtc",
                table: "bf_tournaments",
                column: "CreatedAtUtc");

            migrationBuilder.AddForeignKey(
                name: "FK_bf_matches_bf_participants_ParticipantAId",
                table: "bf_matches",
                column: "ParticipantAId",
                principalTable: "bf_participants",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_bf_matches_bf_participants_ParticipantBId",
                table: "bf_matches",
                column: "ParticipantBId",
                principalTable: "bf_participants",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_bf_matches_bf_participants_WinnerId",
                table: "bf_matches",
                column: "WinnerId",
                principalTable: "bf_participants",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_bf_matches_bf_tournaments_TournamentId",
                table: "bf_matches",
                column: "TournamentId",
                principalTable: "bf_tournaments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_bf_participants_bf_tournaments_TournamentId",
                table: "bf_participants",
                column: "TournamentId",
                principalTable: "bf_tournaments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_bf_tournaments_bf_participants_ChampionParticipantId",
                table: "bf_tournaments");

            migrationBuilder.DropTable(
                name: "bf_matches");

            migrationBuilder.DropTable(
                name: "bf_participants");

            migrationBuilder.DropTable(
                name: "bf_tournaments");
        }
    }
}
