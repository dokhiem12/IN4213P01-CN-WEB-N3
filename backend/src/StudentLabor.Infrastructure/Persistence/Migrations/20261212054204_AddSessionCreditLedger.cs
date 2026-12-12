using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionCreditLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "session_credit_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sessions = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    SourceKind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_session_credit_entries", x => x.Id);
                    table.CheckConstraint("ck_session_credit_activity_result", " \"SourceKind\" <> 'ActivityResult' OR \"Sessions\" >= 0 ");
                    table.CheckConstraint("ck_session_credit_source", " \"SourceKind\" IN ('ActivityResult') ");
                    table.ForeignKey(
                        name: "FK_session_credit_entries_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_session_credit_entries_users_RecordedBy",
                        column: x => x.RecordedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_session_credit_entries_RecordedBy",
                table: "session_credit_entries",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_session_credit_entries_StudentId",
                table: "session_credit_entries",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "ux_session_credit_source",
                table: "session_credit_entries",
                columns: new[] { "SourceKind", "SourceId" },
                unique: true);

            // Copy every confirmed session result into the ledger. Additive; existing rows are untouched.
            migrationBuilder.Sql("""
                INSERT INTO session_credit_entries ("Id", "StudentId", "Sessions", "SourceKind", "SourceId", "RecordedBy", "RecordedAt")
                SELECT gen_random_uuid(), r."StudentId", res."RecognizedSessions", 'ActivityResult', res."RegistrationId",
                       res."ConfirmedBy", res."ConfirmedAt"
                FROM labor_results res
                JOIN labor_registrations r ON r."Id" = res."RegistrationId"
                WHERE res."RecognizedSessions" IS NOT NULL AND r."Status" = 'Completed'
                ON CONFLICT ("SourceKind", "SourceId") DO NOTHING
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "session_credit_entries");
        }
    }
}
