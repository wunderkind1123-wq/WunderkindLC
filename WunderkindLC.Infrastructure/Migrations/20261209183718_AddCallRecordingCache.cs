using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WunderkindLC.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCallRecordingCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CachedAt",
                table: "CallRecordings",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CachedFile",
                table: "CallRecordings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CallRecordings_CachedAt",
                table: "CallRecordings",
                column: "CachedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CallRecordings_CachedAt",
                table: "CallRecordings");

            migrationBuilder.DropColumn(
                name: "CachedAt",
                table: "CallRecordings");

            migrationBuilder.DropColumn(
                name: "CachedFile",
                table: "CallRecordings");
        }
    }
}
