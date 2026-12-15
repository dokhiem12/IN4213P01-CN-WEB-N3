using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCorrectionsAndAreaLeaders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_certificates_student",
                table: "completion_certificates");

            migrationBuilder.AddColumn<bool>(
                name: "ByWeather",
                table: "labor_results",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsAreaLeader",
                table: "labor_registrations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RevocationReason",
                table: "completion_certificates",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RevokedAt",
                table: "completion_certificates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RevokedBy",
                table: "completion_certificates",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "labor_reduction_decisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    RequiredSessions = table.Column<int>(type: "integer", nullable: true),
                    EvidenceReference = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_labor_reduction_decisions", x => x.Id);
                    table.CheckConstraint("ck_reduction_decisions_action", " \"Action\" IN ('Set','Removed') ");
                    table.CheckConstraint("ck_reduction_decisions_values", "CASE WHEN \"Action\" = 'Set' THEN \"RequiredSessions\" > 0 AND \"EvidenceReference\" IS NOT NULL\r\nELSE \"RequiredSessions\" IS NULL AND \"EvidenceReference\" IS NULL END");
                    table.ForeignKey(
                        name: "FK_labor_reduction_decisions_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_labor_reduction_decisions_users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_registrations_area_leader",
                table: "labor_registrations",
                columns: new[] { "ActivityId", "WorkArea" },
                unique: true,
                filter: " \"IsAreaLeader\" AND \"Status\" <> 'Cancelled' ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_registrations_area_leader",
                table: "labor_registrations",
                sql: " NOT \"IsAreaLeader\" OR \"WorkArea\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_completion_certificates_RevokedBy",
                table: "completion_certificates",
                column: "RevokedBy");

            migrationBuilder.CreateIndex(
                name: "ux_certificates_student",
                table: "completion_certificates",
                column: "StudentId",
                unique: true,
                filter: " \"RevokedAt\" IS NULL ");

            migrationBuilder.AddCheckConstraint(
                name: "ck_certificates_revoked",
                table: "completion_certificates",
                sql: "(\"RevokedAt\" IS NULL) = (\"RevokedBy\" IS NULL)\r\nAND (\"RevokedAt\" IS NULL) = (\"RevocationReason\" IS NULL)\r\nAND (\"RevokedAt\" IS NULL OR \"CollectedAt\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_labor_reduction_decisions_DecidedBy",
                table: "labor_reduction_decisions",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_labor_reduction_decisions_StudentId_DecidedAt",
                table: "labor_reduction_decisions",
                columns: new[] { "StudentId", "DecidedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_completion_certificates_users_RevokedBy",
                table: "completion_certificates",
                column: "RevokedBy",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_completion_certificates_users_RevokedBy",
                table: "completion_certificates");

            migrationBuilder.DropTable(
                name: "labor_reduction_decisions");

            migrationBuilder.DropIndex(
                name: "ux_registrations_area_leader",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_registrations_area_leader",
                table: "labor_registrations");

            migrationBuilder.DropIndex(
                name: "IX_completion_certificates_RevokedBy",
                table: "completion_certificates");

            migrationBuilder.DropIndex(
                name: "ux_certificates_student",
                table: "completion_certificates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_certificates_revoked",
                table: "completion_certificates");

            migrationBuilder.DropColumn(
                name: "ByWeather",
                table: "labor_results");

            migrationBuilder.DropColumn(
                name: "IsAreaLeader",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "RevocationReason",
                table: "completion_certificates");

            migrationBuilder.DropColumn(
                name: "RevokedAt",
                table: "completion_certificates");

            migrationBuilder.DropColumn(
                name: "RevokedBy",
                table: "completion_certificates");

            migrationBuilder.CreateIndex(
                name: "ux_certificates_student",
                table: "completion_certificates",
                column: "StudentId",
                unique: true);
        }
    }
}
