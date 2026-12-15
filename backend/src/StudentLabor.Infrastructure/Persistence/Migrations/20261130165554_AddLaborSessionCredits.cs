using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLaborSessionCredits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_results_hours",
                table: "labor_results");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_hours",
                table: "labor_activities");

            migrationBuilder.AlterColumn<decimal>(
                name: "RecognizedHours",
                table: "labor_results",
                type: "numeric(9,2)",
                precision: 9,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,2)",
                oldPrecision: 9,
                oldScale: 2);

            migrationBuilder.AddColumn<int>(
                name: "RecognizedSessions",
                table: "labor_results",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "CreditHours",
                table: "labor_activities",
                type: "numeric(9,2)",
                precision: 9,
                scale: 2,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,2)",
                oldPrecision: 9,
                oldScale: 2);

            migrationBuilder.AddColumn<int>(
                name: "CreditSessions",
                table: "labor_activities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_results_credit",
                table: "labor_results",
                sql: "(\"RecognizedHours\" IS NOT NULL OR \"RecognizedSessions\" IS NOT NULL)\nAND (\"RecognizedHours\" IS NULL OR \"RecognizedHours\" > 0)\nAND (\"RecognizedSessions\" IS NULL OR \"RecognizedSessions\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_credit",
                table: "labor_activities",
                sql: "(\"CreditHours\" IS NOT NULL OR \"CreditSessions\" IS NOT NULL)\nAND (\"CreditHours\" IS NULL OR \"CreditHours\" > 0)\nAND (\"CreditSessions\" IS NULL OR \"CreditSessions\" > 0)");

            migrationBuilder.Sql("""
                UPDATE knowledge_documents SET "Active" = false
                WHERE "SourceLabel" = 'demo-process' AND "Version" = '1.0' AND "IsDemo" AND "Active"
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM labor_activities WHERE "CreditSessions" IS NOT NULL)
                       OR EXISTS (SELECT 1 FROM labor_results WHERE "RecognizedSessions" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Downgrade would remove configured or recognized sessions';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_results_credit",
                table: "labor_results");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_credit",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "RecognizedSessions",
                table: "labor_results");

            migrationBuilder.DropColumn(
                name: "CreditSessions",
                table: "labor_activities");

            migrationBuilder.AlterColumn<decimal>(
                name: "RecognizedHours",
                table: "labor_results",
                type: "numeric(9,2)",
                precision: 9,
                scale: 2,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,2)",
                oldPrecision: 9,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "CreditHours",
                table: "labor_activities",
                type: "numeric(9,2)",
                precision: 9,
                scale: 2,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(9,2)",
                oldPrecision: 9,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_results_hours",
                table: "labor_results",
                sql: " \"RecognizedHours\" > 0 ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_hours",
                table: "labor_activities",
                sql: " \"CreditHours\" > 0 ");
        }
    }
}
