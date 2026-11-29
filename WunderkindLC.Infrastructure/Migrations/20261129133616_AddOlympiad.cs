using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WunderkindLC.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOlympiad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "olympiad_bot_users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TelegramUserId = table.Column<long>(type: "bigint", nullable: false),
                    Username = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FirstName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LastName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Source = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsBlocked = table.Column<bool>(type: "boolean", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    SubscribedUntil = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_bot_users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_broadcasts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    AttachmentsJson = table.Column<string>(type: "text", nullable: false),
                    ButtonsJson = table.Column<string>(type: "text", nullable: false),
                    AudienceJson = table.Column<string>(type: "text", nullable: false),
                    ScheduledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Total = table.Column<int>(type: "integer", nullable: false),
                    Sent = table.Column<int>(type: "integer", nullable: false),
                    Failed = table.Column<int>(type: "integer", nullable: false),
                    Blocked = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    FinishedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_broadcasts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_channels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ChatRef = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    InviteLink = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    LastError = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_channels", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_deliveries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RefId = table.Column<Guid>(type: "uuid", nullable: false),
                    BotUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RegistrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tag = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Error = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_deliveries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    StartsAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Location = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    LocationMapUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: true),
                    OnFull = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RegistrationOpensAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    RegistrationClosesAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    MaxScore = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    ShowScore = table.Column<bool>(type: "boolean", nullable: false),
                    ShowRank = table.Column<bool>(type: "boolean", nullable: false),
                    ShowCertificate = table.Column<bool>(type: "boolean", nullable: false),
                    ShowInvite = table.Column<bool>(type: "boolean", nullable: false),
                    RulesText = table.Column<string>(type: "text", nullable: false),
                    RulesFileUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    RulesFileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RulesDisplay = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    RulesVersion = table.Column<int>(type: "integer", nullable: false),
                    SeatsTaken = table.Column<int>(type: "integer", nullable: false),
                    LastNumber = table.Column<int>(type: "integer", nullable: false),
                    LastWaitlistSeq = table.Column<int>(type: "integer", nullable: false),
                    CheckinClosedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ResultsSentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_events", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_media_cache",
                columns: table => new
                {
                    Path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    FileId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_media_cache", x => x.Path);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    BotUsername = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BotName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GradeFrom = table.Column<int>(type: "integer", nullable: false),
                    GradeTo = table.Column<int>(type: "integer", nullable: false),
                    DefaultOnFull = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    RulesText = table.Column<string>(type: "text", nullable: false),
                    RulesFileUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    RulesFileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RulesDisplay = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    RulesVersion = table.Column<int>(type: "integer", nullable: false),
                    Reminder1Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Reminder1Minutes = table.Column<int>(type: "integer", nullable: false),
                    Reminder2Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Reminder2Minutes = table.Column<int>(type: "integer", nullable: false),
                    ResultShowScore = table.Column<bool>(type: "boolean", nullable: false),
                    ResultShowRank = table.Column<bool>(type: "boolean", nullable: false),
                    ResultShowCertificate = table.Column<bool>(type: "boolean", nullable: false),
                    ResultShowInvite = table.Column<bool>(type: "boolean", nullable: false),
                    InviteText = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    InviteUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CertificateFormat = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    AdminLink = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AdminPhones = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    UpdatedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_templates",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    AttachmentsJson = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_templates", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_participants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BotUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Grade = table.Column<int>(type: "integer", nullable: false),
                    School = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false),
                    LeadId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LeadConvertedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_participants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_olympiad_participants_olympiad_bot_users_BotUserId",
                        column: x => x.BotUserId,
                        principalTable: "olympiad_bot_users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_reminders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OffsetMinutes = table.Column<int>(type: "integer", nullable: true),
                    SendAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Text = table.Column<string>(type: "text", nullable: false),
                    AttachmentsJson = table.Column<string>(type: "text", nullable: false),
                    Target = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    SentCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_reminders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_olympiad_reminders_olympiad_events_EventId",
                        column: x => x.EventId,
                        principalTable: "olympiad_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "olympiad_registrations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    WaitlistSeq = table.Column<int>(type: "integer", nullable: false),
                    QrToken = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RulesAcceptedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    RulesVersion = table.Column<int>(type: "integer", nullable: false),
                    CheckedInAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CheckedInBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CheckinMethod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Score = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    ScoreSource = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ScoreUpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ScoreUpdatedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResultSentScore = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    ResultSentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CreatedVia = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_olympiad_registrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_olympiad_registrations_olympiad_events_EventId",
                        column: x => x.EventId,
                        principalTable: "olympiad_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_olympiad_registrations_olympiad_participants_ParticipantId",
                        column: x => x.ParticipantId,
                        principalTable: "olympiad_participants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_bot_users_TelegramUserId",
                table: "olympiad_bot_users",
                column: "TelegramUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_broadcasts_Status",
                table: "olympiad_broadcasts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_deliveries_Kind_RefId_BotUserId_RegistrationId_Tag",
                table: "olympiad_deliveries",
                columns: new[] { "Kind", "RefId", "BotUserId", "RegistrationId", "Tag" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_deliveries_Status_Id",
                table: "olympiad_deliveries",
                columns: new[] { "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_events_Code",
                table: "olympiad_events",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_events_Status_StartsAt",
                table: "olympiad_events",
                columns: new[] { "Status", "StartsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_participants_BotUserId",
                table: "olympiad_participants",
                column: "BotUserId");

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_participants_Phone",
                table: "olympiad_participants",
                column: "Phone");

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_registrations_EventId_ParticipantId",
                table: "olympiad_registrations",
                columns: new[] { "EventId", "ParticipantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_registrations_ParticipantId",
                table: "olympiad_registrations",
                column: "ParticipantId");

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_registrations_QrToken",
                table: "olympiad_registrations",
                column: "QrToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_reminders_EventId",
                table: "olympiad_reminders",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_olympiad_reminders_Status_EventId",
                table: "olympiad_reminders",
                columns: new[] { "Status", "EventId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "olympiad_broadcasts");

            migrationBuilder.DropTable(
                name: "olympiad_channels");

            migrationBuilder.DropTable(
                name: "olympiad_deliveries");

            migrationBuilder.DropTable(
                name: "olympiad_media_cache");

            migrationBuilder.DropTable(
                name: "olympiad_registrations");

            migrationBuilder.DropTable(
                name: "olympiad_reminders");

            migrationBuilder.DropTable(
                name: "olympiad_settings");

            migrationBuilder.DropTable(
                name: "olympiad_templates");

            migrationBuilder.DropTable(
                name: "olympiad_participants");

            migrationBuilder.DropTable(
                name: "olympiad_events");

            migrationBuilder.DropTable(
                name: "olympiad_bot_users");
        }
    }
}
