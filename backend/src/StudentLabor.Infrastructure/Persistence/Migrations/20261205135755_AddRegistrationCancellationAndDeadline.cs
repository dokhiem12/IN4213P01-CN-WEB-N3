using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRegistrationCancellationAndDeadline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_registrations_activity_student",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_registrations_status",
                table: "labor_registrations");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "labor_registrations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RegistrationDeadline",
                table: "labor_activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_registrations_activity_student",
                table: "labor_registrations",
                columns: new[] { "ActivityId", "StudentId" },
                unique: true,
                filter: " \"Status\" <> 'Cancelled' ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_registrations_cancelled_at",
                table: "labor_registrations",
                sql: " (\"Status\" = 'Cancelled') = (\"CancelledAt\" IS NOT NULL) ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_registrations_status",
                table: "labor_registrations",
                sql: " \"Status\" IN ('Registered','Completed','Absent','Cancelled') ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_registration_deadline",
                table: "labor_activities",
                sql: " \"RegistrationDeadline\" IS NULL OR \"RegistrationDeadline\" <= \"StartAt\" ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $preserve_data$
                BEGIN
                    IF EXISTS (SELECT 1 FROM labor_registrations WHERE "Status" = 'Cancelled')
                       OR EXISTS (SELECT 1 FROM labor_activities WHERE "RegistrationDeadline" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cannot downgrade while cancellation history or registration deadlines exist.';
                    END IF;
                END;
                $preserve_data$;
                """);

            migrationBuilder.DropIndex(
                name: "ux_registrations_activity_student",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_registrations_cancelled_at",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_registrations_status",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_registration_deadline",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "RegistrationDeadline",
                table: "labor_activities");

            migrationBuilder.CreateIndex(
                name: "ux_registrations_activity_student",
                table: "labor_registrations",
                columns: new[] { "ActivityId", "StudentId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_registrations_status",
                table: "labor_registrations",
                sql: " \"Status\" IN ('Registered','Completed','Absent') ");
        }
    }
}
