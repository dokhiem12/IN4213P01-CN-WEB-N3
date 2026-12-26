using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditRemindersCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_session_credit_source",
                table: "session_credit_entries");

            migrationBuilder.CreateTable(
                name: "attendance_corrections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActivityId = table.Column<Guid>(type: "uuid", nullable: false),
                    RegistrationId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    NewAttendance = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OldSessions = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    NewSessions = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attendance_corrections", x => x.Id);
                    table.CheckConstraint("ck_correction_two_people", " \"Status\" NOT IN ('Approved', 'Rejected') OR \"DecidedBy\" <> \"CreatedBy\" ");
                    table.ForeignKey(
                        name: "FK_attendance_corrections_labor_registrations_RegistrationId",
                        column: x => x.RegistrationId,
                        principalTable: "labor_registrations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_attendance_corrections_users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TargetType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_logs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_audit_logs_users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_session_credit_source",
                table: "session_credit_entries",
                sql: " \"SourceKind\" IN ('ActivityResult', 'Adjustment') ");

            migrationBuilder.CreateIndex(
                name: "ux_notifications_reminder",
                table: "notifications",
                columns: new[] { "UserId", "Type", "ReferenceId" },
                unique: true,
                filter: " \"Type\" = 'ActivityReminder' ");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_corrections_CreatedBy",
                table: "attendance_corrections",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_attendance_corrections_RegistrationId_Status_DecidedAt",
                table: "attendance_corrections",
                columns: new[] { "RegistrationId", "Status", "DecidedAt" });

            migrationBuilder.CreateIndex(
                name: "ux_corrections_pending",
                table: "attendance_corrections",
                column: "RegistrationId",
                unique: true,
                filter: " \"Status\" = 'Pending' ");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_ActorId",
                table: "audit_logs",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_At",
                table: "audit_logs",
                column: "At");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attendance_corrections");

            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_session_credit_source",
                table: "session_credit_entries");

            migrationBuilder.DropIndex(
                name: "ux_notifications_reminder",
                table: "notifications");

            migrationBuilder.AddCheckConstraint(
                name: "ck_session_credit_source",
                table: "session_credit_entries",
                sql: " \"SourceKind\" IN ('ActivityResult') ");
        }
    }
}
