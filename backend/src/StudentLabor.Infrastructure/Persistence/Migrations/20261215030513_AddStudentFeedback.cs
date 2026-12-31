using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentFeedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "student_feedback",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActivityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reply = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RepliedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RepliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_feedback", x => x.Id);
                    table.CheckConstraint("ck_feedback_content", "((\"ActivityId\" IS NULL AND \"Rating\" IS NULL AND \"Message\" IS NOT NULL)\nOR (\"ActivityId\" IS NOT NULL AND \"Rating\" IS NOT NULL AND \"Rating\" BETWEEN 1 AND 5))\nAND (\"Message\" IS NULL OR btrim(\"Message\") <> '')");
                    table.CheckConstraint("ck_feedback_reply", "(\"Reply\" IS NULL AND \"RepliedBy\" IS NULL AND \"RepliedAt\" IS NULL)\nOR (\"Reply\" IS NOT NULL AND btrim(\"Reply\") <> '' AND \"RepliedBy\" IS NOT NULL AND \"RepliedAt\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_student_feedback_labor_activities_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "labor_activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_feedback_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_feedback_users_RepliedBy",
                        column: x => x.RepliedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_student_feedback_ActivityId",
                table: "student_feedback",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_student_feedback_RepliedBy",
                table: "student_feedback",
                column: "RepliedBy");

            migrationBuilder.CreateIndex(
                name: "IX_student_feedback_StudentId_SubmittedAt",
                table: "student_feedback",
                columns: new[] { "StudentId", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_student_feedback_SubmittedAt",
                table: "student_feedback",
                column: "SubmittedAt");

            migrationBuilder.CreateIndex(
                name: "ux_feedback_student_activity",
                table: "student_feedback",
                columns: new[] { "StudentId", "ActivityId" },
                unique: true,
                filter: " \"ActivityId\" IS NOT NULL ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "student_feedback");
        }
    }
}
