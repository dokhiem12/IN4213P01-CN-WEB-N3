using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AlignWithCurrentLaborProcess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WorkArea",
                table: "labor_registrations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EndedEarlyAt",
                table: "labor_activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Weather",
                table: "labor_activities",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WeatherNote",
                table: "labor_activities",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkCategory",
                table: "labor_activities",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "CampusCleaning");

            migrationBuilder.CreateTable(
                name: "completion_certificates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TotalSessions = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    RequiredSessions = table.Column<int>(type: "integer", nullable: false),
                    IssuedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PickupFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CollectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CollectedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_completion_certificates", x => x.Id);
                    table.CheckConstraint("ck_certificates_collected", "(\"CollectedAt\" IS NULL) = (\"CollectedBy\" IS NULL)\nAND (\"CollectedAt\" IS NULL OR \"CollectedAt\" >= \"PickupFrom\")");
                    table.CheckConstraint("ck_certificates_sessions", " \"RequiredSessions\" > 0 AND \"TotalSessions\" >= \"RequiredSessions\" AND \"PickupFrom\" > \"IssuedAt\" ");
                    table.ForeignKey(
                        name: "FK_completion_certificates_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_completion_certificates_users_CollectedBy",
                        column: x => x.CollectedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_completion_certificates_users_IssuedBy",
                        column: x => x.IssuedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "labor_reductions",
                columns: table => new
                {
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequiredSessions = table.Column<int>(type: "integer", nullable: false),
                    EvidenceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_labor_reductions", x => x.StudentId);
                    table.CheckConstraint("ck_labor_reductions_required", " \"RequiredSessions\" > 0 ");
                    table.ForeignKey(
                        name: "FK_labor_reductions_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_labor_reductions_users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_labor_registrations_ActivityId_WorkArea",
                table: "labor_registrations",
                columns: new[] { "ActivityId", "WorkArea" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_weather",
                table: "labor_activities",
                sql: "(\"Weather\" IS NULL OR \"Weather\" IN ('LightRain','HeavyRain'))\nAND (\"Weather\" IS NOT NULL OR (\"WeatherNote\" IS NULL AND \"EndedEarlyAt\" IS NULL))\nAND (\"EndedEarlyAt\" IS NULL OR (\"EndedEarlyAt\" >= \"StartAt\" AND \"EndedEarlyAt\" < \"EndAt\"))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_work_category",
                table: "labor_activities",
                sql: " \"WorkCategory\" IN ('CampusCleaning','EventSupport') ");

            migrationBuilder.CreateIndex(
                name: "IX_completion_certificates_CollectedBy",
                table: "completion_certificates",
                column: "CollectedBy");

            migrationBuilder.CreateIndex(
                name: "IX_completion_certificates_IssuedBy",
                table: "completion_certificates",
                column: "IssuedBy");

            migrationBuilder.CreateIndex(
                name: "ux_certificates_number",
                table: "completion_certificates",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_certificates_student",
                table: "completion_certificates",
                column: "StudentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_labor_reductions_DecidedBy",
                table: "labor_reductions",
                column: "DecidedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "completion_certificates");

            migrationBuilder.DropTable(
                name: "labor_reductions");

            migrationBuilder.DropIndex(
                name: "IX_labor_registrations_ActivityId_WorkArea",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_weather",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_work_category",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "WorkArea",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "EndedEarlyAt",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "Weather",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "WeatherNote",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "WorkCategory",
                table: "labor_activities");
        }
    }
}
