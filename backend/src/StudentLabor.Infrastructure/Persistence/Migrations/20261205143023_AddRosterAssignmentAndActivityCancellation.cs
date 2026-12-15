using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRosterAssignmentAndActivityCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_status",
                table: "labor_activities");

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedBy",
                table: "labor_registrations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CancelledByActivity",
                table: "labor_registrations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "labor_activities",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "labor_activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledBy",
                table: "labor_activities",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletionCriteria",
                table: "labor_activities",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EligibleClassName",
                table: "labor_activities",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EligibleFaculty",
                table: "labor_activities",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnrollmentMode",
                table: "labor_activities",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "SelfRegistration");

            migrationBuilder.CreateIndex(
                name: "IX_labor_registrations_AssignedBy",
                table: "labor_registrations",
                column: "AssignedBy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_registrations_activity_cancellation",
                table: "labor_registrations",
                sql: " NOT \"CancelledByActivity\" OR \"Status\" = 'Cancelled' ");

            migrationBuilder.CreateIndex(
                name: "IX_labor_activities_CancelledBy",
                table: "labor_activities",
                column: "CancelledBy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_cancellation_details",
                table: "labor_activities",
                sql: "CASE WHEN \"Status\" = 'Cancelled' THEN\n    \"CancelledAt\" IS NOT NULL AND \"CancelledBy\" IS NOT NULL AND \"CancellationReason\" IS NOT NULL\nELSE \"CancelledAt\" IS NULL AND \"CancelledBy\" IS NULL AND \"CancellationReason\" IS NULL END");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_enrollment_mode",
                table: "labor_activities",
                sql: " \"EnrollmentMode\" IN ('SelfRegistration','Assigned','Mixed') ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_status",
                table: "labor_activities",
                sql: " \"Status\" IN ('Draft','Open','Closed','Completed','Cancelled') ");

            migrationBuilder.AddForeignKey(
                name: "FK_labor_activities_users_CancelledBy",
                table: "labor_activities",
                column: "CancelledBy",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_labor_registrations_users_AssignedBy",
                table: "labor_registrations",
                column: "AssignedBy",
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
                    IF EXISTS (SELECT 1 FROM labor_activities WHERE "Status" = 'Cancelled'
                        OR "EnrollmentMode" <> 'SelfRegistration' OR "EligibleClassName" IS NOT NULL
                        OR "EligibleFaculty" IS NOT NULL OR "CompletionCriteria" IS NOT NULL)
                       OR EXISTS (SELECT 1 FROM labor_registrations WHERE "AssignedBy" IS NOT NULL OR "CancelledByActivity") THEN
                        RAISE EXCEPTION 'Cannot downgrade while roster settings, assignments or activity cancellations exist.';
                    END IF;
                END;
                $preserve_data$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_labor_activities_users_CancelledBy",
                table: "labor_activities");

            migrationBuilder.DropForeignKey(
                name: "FK_labor_registrations_users_AssignedBy",
                table: "labor_registrations");

            migrationBuilder.DropIndex(
                name: "IX_labor_registrations_AssignedBy",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_registrations_activity_cancellation",
                table: "labor_registrations");

            migrationBuilder.DropIndex(
                name: "IX_labor_activities_CancelledBy",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_cancellation_details",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_enrollment_mode",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_status",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "AssignedBy",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "CancelledByActivity",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "CompletionCriteria",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "EligibleClassName",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "EligibleFaculty",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "EnrollmentMode",
                table: "labor_activities");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_status",
                table: "labor_activities",
                sql: " \"Status\" IN ('Draft','Open','Closed','Completed') ");
        }
    }
}
