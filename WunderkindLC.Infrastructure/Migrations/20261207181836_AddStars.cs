using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WunderkindLC.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStars : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Participation",
                table: "JournalEntries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "StarsMode",
                table: "CenterMeta",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "pilot");

            migrationBuilder.AddColumn<string>(
                name: "StarsPilotTeacherIds",
                table: "CenterMeta",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "GroupStarSettings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    GroupId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PresentPts = table.Column<int>(type: "integer", nullable: false),
                    PunctualPts = table.Column<int>(type: "integer", nullable: false),
                    HomeworkDonePts = table.Column<int>(type: "integer", nullable: false),
                    HomeworkPartialPts = table.Column<int>(type: "integer", nullable: false),
                    ParticipationMax = table.Column<int>(type: "integer", nullable: false),
                    TestMaxPts = table.Column<int>(type: "integer", nullable: false),
                    RewardsJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    PrizesJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupStarSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StarRewardsGiven",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    GroupId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StudentId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Threshold = table.Column<int>(type: "integer", nullable: false),
                    RewardName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GivenAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    GivenByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StarRewardsGiven", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GroupStarSettings_GroupId",
                table: "GroupStarSettings",
                column: "GroupId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StarRewardsGiven_GroupId_StudentId_Threshold",
                table: "StarRewardsGiven",
                columns: new[] { "GroupId", "StudentId", "Threshold" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GroupStarSettings");

            migrationBuilder.DropTable(
                name: "StarRewardsGiven");

            migrationBuilder.DropColumn(
                name: "Participation",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "StarsMode",
                table: "CenterMeta");

            migrationBuilder.DropColumn(
                name: "StarsPilotTeacherIds",
                table: "CenterMeta");
        }
    }
}
