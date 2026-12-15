using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceVisitsAndPartialRecognition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_results_credit",
                table: "labor_results");

            migrationBuilder.AlterColumn<decimal>(
                name: "RecognizedSessions",
                table: "labor_results",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecognitionReason",
                table: "labor_results",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckedInAt",
                table: "attendance",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CheckedInBy",
                table: "attendance",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckedOutAt",
                table: "attendance",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CheckedOutBy",
                table: "attendance",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_results_credit",
                table: "labor_results",
                sql: "(\"RecognizedHours\" IS NOT NULL OR \"RecognizedSessions\" IS NOT NULL)\nAND (\"RecognizedHours\" IS NULL OR \"RecognizedHours\" > 0)\nAND (\"RecognizedSessions\" IS NULL OR \"RecognizedSessions\" >= 0)");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_CheckedInBy",
                table: "attendance",
                column: "CheckedInBy");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_CheckedOutBy",
                table: "attendance",
                column: "CheckedOutBy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_attendance_visit_order",
                table: "attendance",
                sql: " \"CheckedInAt\" IS NULL OR \"CheckedOutAt\" IS NULL OR \"CheckedInAt\" <= \"CheckedOutAt\" ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_attendance_visit_recorded_by",
                table: "attendance",
                sql: "(\"CheckedInAt\" IS NULL) = (\"CheckedInBy\" IS NULL)\nAND (\"CheckedOutAt\" IS NULL) = (\"CheckedOutBy\" IS NULL)\nAND (\"Status\" = 'Present' OR (\"CheckedInAt\" IS NULL AND \"CheckedOutAt\" IS NULL))");

            migrationBuilder.AddForeignKey(
                name: "FK_attendance_users_CheckedInBy",
                table: "attendance",
                column: "CheckedInBy",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_attendance_users_CheckedOutBy",
                table: "attendance",
                column: "CheckedOutBy",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $preserve_data$
                BEGIN
                    IF EXISTS (SELECT 1 FROM attendance WHERE "CheckedInAt" IS NOT NULL OR "CheckedOutAt" IS NOT NULL)
                       OR EXISTS (SELECT 1 FROM labor_results WHERE "RecognitionReason" IS NOT NULL
                           OR "RecognizedSessions" = 0 OR "RecognizedSessions" <> trunc("RecognizedSessions")) THEN
                        RAISE EXCEPTION 'Cannot downgrade while attendance visits or expanded labor results exist.';
                    END IF;
                END;
                $preserve_data$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_attendance_users_CheckedInBy",
                table: "attendance");

            migrationBuilder.DropForeignKey(
                name: "FK_attendance_users_CheckedOutBy",
                table: "attendance");

            migrationBuilder.DropCheckConstraint(
                name: "ck_results_credit",
                table: "labor_results");

            migrationBuilder.DropIndex(
                name: "IX_attendance_CheckedInBy",
                table: "attendance");

            migrationBuilder.DropIndex(
                name: "IX_attendance_CheckedOutBy",
                table: "attendance");

            migrationBuilder.DropCheckConstraint(
                name: "ck_attendance_visit_order",
                table: "attendance");

            migrationBuilder.DropCheckConstraint(
                name: "ck_attendance_visit_recorded_by",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "RecognitionReason",
                table: "labor_results");

            migrationBuilder.DropColumn(
                name: "CheckedInAt",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckedInBy",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckedOutAt",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckedOutBy",
                table: "attendance");

            migrationBuilder.AlterColumn<int>(
                name: "RecognizedSessions",
                table: "labor_results",
                type: "integer",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(12,2)",
                oldPrecision: 12,
                oldScale: 2,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_results_credit",
                table: "labor_results",
                sql: "(\"RecognizedHours\" IS NOT NULL OR \"RecognizedSessions\" IS NOT NULL)\nAND (\"RecognizedHours\" IS NULL OR \"RecognizedHours\" > 0)\nAND (\"RecognizedSessions\" IS NULL OR \"RecognizedSessions\" > 0)");
        }
    }
}
