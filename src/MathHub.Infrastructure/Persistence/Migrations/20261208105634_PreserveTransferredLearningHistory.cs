using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PreserveTransferredLearningHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "left_at",
                schema: "groups",
                table: "enrollments",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "left_at",
                schema: "groups",
                table: "enrollments");
        }
    }
}
