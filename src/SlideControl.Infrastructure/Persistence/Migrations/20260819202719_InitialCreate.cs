using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SlideControl.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SlideDevices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Host = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    EncryptedDeviceCode = table.Column<string>(type: "TEXT", nullable: false),
                    MacAddress = table.Column<string>(type: "TEXT", nullable: true),
                    BoardRevision = table.Column<int>(type: "INTEGER", nullable: true),
                    CurtainType = table.Column<int>(type: "INTEGER", nullable: true),
                    LastKnownPosition = table.Column<double>(type: "REAL", nullable: true),
                    LastKnownTouchGo = table.Column<bool>(type: "INTEGER", nullable: true),
                    LastSeenUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LastPollSucceeded = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastError = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlideDevices", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SlideDevices_Host",
                table: "SlideDevices",
                column: "Host",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SlideDevices");
        }
    }
}
