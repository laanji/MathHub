using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteCoreRequirements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "answer_type",
                schema: "assessment",
                table: "questions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "SingleChoice");

            migrationBuilder.AddColumn<decimal>(
                name: "numeric_tolerance",
                schema: "assessment",
                table: "questions",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "rank",
                schema: "assessment",
                table: "questions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "cohort_definition_id",
                schema: "groups",
                table: "cohort_groups",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "age_cohorts",
                schema: "groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    min_age = table.Column<int>(type: "integer", nullable: false),
                    max_age = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_age_cohorts", x => x.id);
                    table.CheckConstraint("ck_cohort_ages", "min_age>=5 AND max_age<=100 AND min_age<=max_age");
                });

            migrationBuilder.CreateTable(
                name: "cohort_policy",
                schema: "groups",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cohort_policy", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mail_outbox",
                schema: "notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    purpose = table.Column<string>(type: "text", nullable: false),
                    recipient = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    body = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    cancelled = table.Column<bool>(type: "boolean", nullable: false),
                    last_failure = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mail_outbox", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cohort_groups_cohort_definition_id",
                schema: "groups",
                table: "cohort_groups",
                column: "cohort_definition_id");

            migrationBuilder.CreateIndex(
                name: "IX_age_cohorts_revision_min_age",
                schema: "groups",
                table: "age_cohorts",
                columns: new[] { "revision", "min_age" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_mail_outbox_sent_at_cancelled_next_attempt_at",
                schema: "notifications",
                table: "mail_outbox",
                columns: new[] { "sent_at", "cancelled", "next_attempt_at" });

            migrationBuilder.AddForeignKey(
                name: "FK_cohort_groups_age_cohorts_cohort_definition_id",
                schema: "groups",
                table: "cohort_groups",
                column: "cohort_definition_id",
                principalSchema: "groups",
                principalTable: "age_cohorts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_cohort_groups_age_cohorts_cohort_definition_id",
                schema: "groups",
                table: "cohort_groups");

            migrationBuilder.DropTable(
                name: "age_cohorts",
                schema: "groups");

            migrationBuilder.DropTable(
                name: "cohort_policy",
                schema: "groups");

            migrationBuilder.DropTable(
                name: "mail_outbox",
                schema: "notifications");

            migrationBuilder.DropIndex(
                name: "IX_cohort_groups_cohort_definition_id",
                schema: "groups",
                table: "cohort_groups");

            migrationBuilder.DropColumn(
                name: "answer_type",
                schema: "assessment",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "numeric_tolerance",
                schema: "assessment",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "rank",
                schema: "assessment",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "cohort_definition_id",
                schema: "groups",
                table: "cohort_groups");
        }
    }
}
