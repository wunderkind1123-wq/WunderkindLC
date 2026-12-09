using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WunderkindLC.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCallRecordings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CallRecChannelId",
                table: "CenterMeta",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CallRecorderDevices",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastUploadAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CallRecorderDevices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CallRecordings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    ClientId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DeviceId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OperatorUserId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OperatorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PhoneKey = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Direction = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DurationSec = table.Column<int>(type: "integer", nullable: false),
                    LeadId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Result = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AudioState = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    TempFile = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    OriginalBytes = table.Column<long>(type: "bigint", nullable: false),
                    StoredBytes = table.Column<long>(type: "bigint", nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TelegramChatId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    TelegramMessageId = table.Column<int>(type: "integer", nullable: true),
                    TelegramFileId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    StoredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CallRecordings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CallRecorderDevices_TokenHash",
                table: "CallRecorderDevices",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CallRecorderDevices_UserId",
                table: "CallRecorderDevices",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_CallRecordings_AudioState",
                table: "CallRecordings",
                column: "AudioState");

            migrationBuilder.CreateIndex(
                name: "IX_CallRecordings_ClientId",
                table: "CallRecordings",
                column: "ClientId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CallRecordings_LeadId_StartedAt",
                table: "CallRecordings",
                columns: new[] { "LeadId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CallRecordings_OperatorUserId_StartedAt",
                table: "CallRecordings",
                columns: new[] { "OperatorUserId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CallRecordings_StartedAt",
                table: "CallRecordings",
                column: "StartedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CallRecorderDevices");

            migrationBuilder.DropTable(
                name: "CallRecordings");

            migrationBuilder.DropColumn(
                name: "CallRecChannelId",
                table: "CenterMeta");
        }
    }
}
