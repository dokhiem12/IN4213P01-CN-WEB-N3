using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClassRegistrationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsClassRepresentative",
                table: "students",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "class_registration_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RepresentativeStudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Faculty = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PreferredDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PreferredSession = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    PreferredWork = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    AvailabilityNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DecisionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ActivityId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_class_registration_requests", x => x.Id);
                    table.CheckConstraint("ck_class_requests_activity", " (\"Status\" = 'ActivityCreated') = (\"ActivityId\" IS NOT NULL) ");
                    table.CheckConstraint("ck_class_requests_reason", " \"Status\" NOT IN ('NeedsRevision','Rejected') OR btrim(coalesce(\"DecisionReason\", '')) <> '' ");
                    table.CheckConstraint("ck_class_requests_session", " \"PreferredSession\" IN ('Morning','Afternoon') ");
                    table.CheckConstraint("ck_class_requests_status", " \"Status\" IN ('Draft','Pending','NeedsRevision','Rejected','ActivityCreated') ");
                    table.CheckConstraint("ck_class_requests_work", " \"PreferredWork\" IS NULL OR \"PreferredWork\" IN ('CampusCleaning','EventSupport') ");
                    table.ForeignKey(
                        name: "FK_class_registration_requests_labor_activities_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "labor_activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_class_registration_requests_students_RepresentativeStudentId",
                        column: x => x.RepresentativeStudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "class_request_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    MemberCount = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_class_request_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_class_request_events_class_registration_requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "class_registration_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_class_request_events_users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "class_request_members",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EnrollmentCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_class_request_members", x => new { x.RequestId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_class_request_members_class_registration_requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "class_registration_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_class_request_members_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_students_class_representative",
                table: "students",
                column: "ClassName",
                unique: true,
                filter: " \"IsClassRepresentative\" ");

            migrationBuilder.CreateIndex(
                name: "ix_class_requests_representative",
                table: "class_registration_requests",
                columns: new[] { "RepresentativeStudentId", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "ix_class_requests_status",
                table: "class_registration_requests",
                columns: new[] { "Status", "SubmittedAt" });

            migrationBuilder.CreateIndex(
                name: "ux_class_requests_activity",
                table: "class_registration_requests",
                column: "ActivityId",
                unique: true,
                filter: " \"ActivityId\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_class_request_events_ActorUserId",
                table: "class_request_events",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "ix_class_request_events_request",
                table: "class_request_events",
                columns: new[] { "RequestId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_class_request_members_StudentId",
                table: "class_request_members",
                column: "StudentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "class_request_events");

            migrationBuilder.DropTable(
                name: "class_request_members");

            migrationBuilder.DropTable(
                name: "class_registration_requests");

            migrationBuilder.DropIndex(
                name: "ux_students_class_representative",
                table: "students");

            migrationBuilder.DropColumn(
                name: "IsClassRepresentative",
                table: "students");
        }
    }
}
