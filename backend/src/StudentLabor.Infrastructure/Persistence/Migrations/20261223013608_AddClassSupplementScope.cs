using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClassSupplementScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PriorityClassName",
                table: "labor_activities",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PriorityUntil",
                table: "labor_activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Supplement",
                table: "class_registration_requests",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            // Requests approved before this migration keep the enrollment rules their activity was created with.
            migrationBuilder.Sql("""
                UPDATE class_registration_requests AS r
                SET "Supplement" = CASE
                    WHEN a."EnrollmentMode" = 'Assigned' THEN 'None'
                    WHEN a."EligibleClassName" IS NOT NULL THEN 'SameClass'
                    WHEN a."EligibleFaculty" IS NOT NULL THEN 'SameFaculty'
                    ELSE 'WholeSchool' END
                FROM labor_activities AS a
                WHERE r."ActivityId" = a."Id" AND r."Status" = 'ActivityCreated';
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_class_priority",
                table: "labor_activities",
                sql: " (\"PriorityClassName\" IS NULL) = (\"PriorityUntil\" IS NULL) ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_class_requests_supplement",
                table: "class_registration_requests",
                sql: "(\"Supplement\" IS NULL OR \"Supplement\" IN ('None','SameClass','SameFaculty','WholeSchool','ClassPriorityThenSchool'))\nAND ((\"Status\" = 'ActivityCreated') = (\"Supplement\" IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_class_priority",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_class_requests_supplement",
                table: "class_registration_requests");

            migrationBuilder.DropColumn(
                name: "PriorityClassName",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "PriorityUntil",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "Supplement",
                table: "class_registration_requests");
        }
    }
}
