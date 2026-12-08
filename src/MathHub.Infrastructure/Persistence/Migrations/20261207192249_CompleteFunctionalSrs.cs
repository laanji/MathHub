using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MathHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteFunctionalSrs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "baseline_score",
                schema: "assessment",
                table: "tests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "challenge_rank",
                schema: "assessment",
                table: "tests",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "assessment",
                table: "tests",
                type: "text",
                nullable: false,
                defaultValue: "Entry");

            migrationBuilder.AddColumn<Guid>(
                name: "module_id",
                schema: "assessment",
                table: "tests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "parent_test_id",
                schema: "assessment",
                table: "tests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "availability_json",
                schema: "learning",
                table: "teachers",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "experience",
                schema: "learning",
                table: "teachers",
                type: "text",
                nullable: false,
                defaultValue: "Досвід не зазначено");

            migrationBuilder.AddColumn<decimal>(
                name: "individual_price",
                schema: "learning",
                table: "teachers",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 400m);

            migrationBuilder.AddColumn<string>(
                name: "rank_codes_json",
                schema: "learning",
                table: "teachers",
                type: "text",
                nullable: false,
                defaultValue: "[\"S\",\"E\",\"I\",\"A\",\"P\",\"M\"]");

            migrationBuilder.AddColumn<string>(
                name: "format",
                schema: "learning",
                table: "lessons",
                type: "text",
                nullable: false,
                defaultValue: "Group");

            migrationBuilder.AddColumn<string>(
                name: "location",
                schema: "learning",
                table: "lessons",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "study_mode",
                schema: "learning",
                table: "lessons",
                type: "text",
                nullable: false,
                defaultValue: "Online");

            migrationBuilder.AddColumn<decimal>(
                name: "comparison_price",
                schema: "groups",
                table: "courses",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "format",
                schema: "groups",
                table: "courses",
                type: "text",
                nullable: false,
                defaultValue: "Group");

            migrationBuilder.AddColumn<string>(
                name: "location",
                schema: "groups",
                table: "courses",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "max_age",
                schema: "groups",
                table: "courses",
                type: "integer",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<int>(
                name: "min_age",
                schema: "groups",
                table: "courses",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "purpose",
                schema: "groups",
                table: "courses",
                type: "text",
                nullable: false,
                defaultValue: "Foundation");

            migrationBuilder.AddColumn<string>(
                name: "study_mode",
                schema: "groups",
                table: "courses",
                type: "text",
                nullable: false,
                defaultValue: "Online");

            migrationBuilder.AddColumn<Guid>(
                name: "teacher_id",
                schema: "groups",
                table: "courses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "weekly_lessons",
                schema: "groups",
                table: "courses",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.CreateTable(
                name: "certificates",
                schema: "assessment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    test_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    student_name = table.Column<string>(type: "text", nullable: false),
                    module_title = table.Column<string>(type: "text", nullable: false),
                    initial_score = table.Column<int>(type: "integer", nullable: false),
                    final_score = table.Column<int>(type: "integer", nullable: false),
                    rank = table.Column<string>(type: "text", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_certificates", x => x.id);
                    table.ForeignKey(
                        name: "FK_certificates_tests_test_id",
                        column: x => x.test_id,
                        principalSchema: "assessment",
                        principalTable: "tests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "league_profiles",
                schema: "gamification",
                columns: table => new
                {
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    alias = table.Column<string>(type: "text", nullable: false),
                    opt_in = table.Column<bool>(type: "boolean", nullable: false),
                    parent_consent = table.Column<bool>(type: "boolean", nullable: false),
                    changed_by = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_league_profiles", x => x.student_id);
                    table.ForeignKey(
                        name: "FK_league_profiles_users_student_id",
                        column: x => x.student_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "modules",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_modules", x => x.id);
                    table.ForeignKey(
                        name: "FK_modules_cohort_groups_group_id",
                        column: x => x.group_id,
                        principalSchema: "groups",
                        principalTable: "cohort_groups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reviews",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    hidden = table.Column<bool>(type: "boolean", nullable: false),
                    moderation_reason = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reviews", x => x.id);
                    table.CheckConstraint("ck_review_rating", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_reviews_teachers_teacher_id",
                        column: x => x.teacher_id,
                        principalSchema: "learning",
                        principalTable: "teachers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reviews_users_student_id",
                        column: x => x.student_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "school_settings",
                schema: "platform",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    retake_days = table.Column<int>(type: "integer", nullable: false),
                    reservation_minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_school_settings", x => x.id);
                    table.CheckConstraint("ck_school_settings", "retake_days BETWEEN 1 AND 365 AND reservation_minutes BETWEEN 1 AND 120");
                });

            migrationBuilder.CreateTable(
                name: "teacher_documents",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_id = table.Column<Guid>(type: "uuid", nullable: false),
                    upload_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    decision = table.Column<string>(type: "text", nullable: false),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_teacher_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_teacher_documents_teachers_teacher_id",
                        column: x => x.teacher_id,
                        principalSchema: "learning",
                        principalTable: "teachers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_teacher_documents_uploads_upload_id",
                        column: x => x.upload_id,
                        principalSchema: "learning",
                        principalTable: "uploads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "module_participants",
                schema: "learning",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    module_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    initial_score = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_module_participants", x => x.id);
                    table.ForeignKey(
                        name: "FK_module_participants_modules_module_id",
                        column: x => x.module_id,
                        principalSchema: "learning",
                        principalTable: "modules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_module_participants_users_student_id",
                        column: x => x.student_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tests_module_id",
                schema: "assessment",
                table: "tests",
                column: "module_id");

            migrationBuilder.CreateIndex(
                name: "IX_tests_parent_test_id",
                schema: "assessment",
                table: "tests",
                column: "parent_test_id",
                unique: true,
                filter: "parent_test_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_tests_student_id_module_id",
                schema: "assessment",
                table: "tests",
                columns: new[] { "student_id", "module_id" },
                unique: true,
                filter: "module_id IS NOT NULL AND kind='Exit'");

            migrationBuilder.CreateIndex(
                name: "IX_courses_teacher_id",
                schema: "groups",
                table: "courses",
                column: "teacher_id");

            migrationBuilder.CreateIndex(
                name: "IX_certificates_code",
                schema: "assessment",
                table: "certificates",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_certificates_test_id",
                schema: "assessment",
                table: "certificates",
                column: "test_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_module_participants_module_id_student_id",
                schema: "learning",
                table: "module_participants",
                columns: new[] { "module_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_module_participants_student_id",
                schema: "learning",
                table: "module_participants",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_modules_group_id",
                schema: "learning",
                table: "modules",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "IX_reviews_student_id",
                schema: "learning",
                table: "reviews",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_reviews_teacher_id_student_id",
                schema: "learning",
                table: "reviews",
                columns: new[] { "teacher_id", "student_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_teacher_documents_teacher_id_upload_id",
                schema: "learning",
                table: "teacher_documents",
                columns: new[] { "teacher_id", "upload_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_teacher_documents_upload_id",
                schema: "learning",
                table: "teacher_documents",
                column: "upload_id");

            migrationBuilder.AddForeignKey(
                name: "FK_courses_teachers_teacher_id",
                schema: "groups",
                table: "courses",
                column: "teacher_id",
                principalSchema: "learning",
                principalTable: "teachers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_tests_modules_module_id",
                schema: "assessment",
                table: "tests",
                column: "module_id",
                principalSchema: "learning",
                principalTable: "modules",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_courses_teachers_teacher_id",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropForeignKey(
                name: "FK_tests_modules_module_id",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropTable(
                name: "certificates",
                schema: "assessment");

            migrationBuilder.DropTable(
                name: "league_profiles",
                schema: "gamification");

            migrationBuilder.DropTable(
                name: "module_participants",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "reviews",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "school_settings",
                schema: "platform");

            migrationBuilder.DropTable(
                name: "teacher_documents",
                schema: "learning");

            migrationBuilder.DropTable(
                name: "modules",
                schema: "learning");

            migrationBuilder.DropIndex(
                name: "IX_tests_module_id",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropIndex(
                name: "IX_tests_parent_test_id",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropIndex(
                name: "IX_tests_student_id_module_id",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropIndex(
                name: "IX_courses_teacher_id",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "baseline_score",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropColumn(
                name: "challenge_rank",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropColumn(
                name: "kind",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropColumn(
                name: "module_id",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropColumn(
                name: "parent_test_id",
                schema: "assessment",
                table: "tests");

            migrationBuilder.DropColumn(
                name: "availability_json",
                schema: "learning",
                table: "teachers");

            migrationBuilder.DropColumn(
                name: "experience",
                schema: "learning",
                table: "teachers");

            migrationBuilder.DropColumn(
                name: "individual_price",
                schema: "learning",
                table: "teachers");

            migrationBuilder.DropColumn(
                name: "rank_codes_json",
                schema: "learning",
                table: "teachers");

            migrationBuilder.DropColumn(
                name: "format",
                schema: "learning",
                table: "lessons");

            migrationBuilder.DropColumn(
                name: "location",
                schema: "learning",
                table: "lessons");

            migrationBuilder.DropColumn(
                name: "study_mode",
                schema: "learning",
                table: "lessons");

            migrationBuilder.DropColumn(
                name: "comparison_price",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "format",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "location",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "max_age",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "min_age",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "purpose",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "study_mode",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "teacher_id",
                schema: "groups",
                table: "courses");

            migrationBuilder.DropColumn(
                name: "weekly_lessons",
                schema: "groups",
                table: "courses");
        }
    }
}
