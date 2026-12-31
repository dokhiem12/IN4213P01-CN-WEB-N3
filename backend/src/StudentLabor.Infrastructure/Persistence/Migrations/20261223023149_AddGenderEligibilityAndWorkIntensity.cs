using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGenderEligibilityAndWorkIntensity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "students",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GenderEligibility",
                table: "labor_activities",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "All");

            migrationBuilder.AddColumn<string>(
                name: "WorkIntensity",
                table: "labor_activities",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Mixed");

            migrationBuilder.AddCheckConstraint(
                name: "ck_students_gender",
                table: "students",
                sql: " \"Gender\" IS NULL OR \"Gender\" IN ('Male','Female') ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_gender_eligibility",
                table: "labor_activities",
                sql: " \"GenderEligibility\" IN ('All','MaleOnly','FemaleOnly') ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_work_intensity",
                table: "labor_activities",
                sql: " \"WorkIntensity\" IN ('Light','Heavy','Mixed') ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_students_gender",
                table: "students");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_gender_eligibility",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_work_intensity",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "students");

            migrationBuilder.DropColumn(
                name: "GenderEligibility",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "WorkIntensity",
                table: "labor_activities");
        }
    }
}
