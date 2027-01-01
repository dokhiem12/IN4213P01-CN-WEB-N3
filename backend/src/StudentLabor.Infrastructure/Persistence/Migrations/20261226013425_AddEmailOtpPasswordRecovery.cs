using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailOtpPasswordRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SchoolEmailVerifiedAt",
                table: "students",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SchoolEmailVerifiedBy",
                table: "students",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "email_password_reset_otps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    OtpHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    OtpExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                    LastSentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SendCount = table.Column<int>(type: "integer", nullable: false),
                    SendWindowStartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResetTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ResetTokenExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_email_password_reset_otps", x => x.Id);
                    table.CheckConstraint("ck_email_otps_counts", " \"FailedAttempts\" >= 0 AND \"SendCount\" >= 0 AND \"Version\" >= 0 ");
                    table.ForeignKey(
                        name: "FK_email_password_reset_otps_students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_students_school_email",
                table: "students",
                column: "SchoolEmail");

            migrationBuilder.CreateIndex(
                name: "IX_students_SchoolEmailVerifiedBy",
                table: "students",
                column: "SchoolEmailVerifiedBy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_students_school_email_verified",
                table: "students",
                sql: "(\"SchoolEmailVerifiedAt\" IS NULL) = (\"SchoolEmailVerifiedBy\" IS NULL)\nAND (\"SchoolEmailVerifiedAt\" IS NULL OR \"SchoolEmail\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ux_email_otps_reset_token",
                table: "email_password_reset_otps",
                column: "ResetTokenHash",
                unique: true,
                filter: " \"ResetTokenHash\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "ux_email_otps_student",
                table: "email_password_reset_otps",
                column: "StudentId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_students_users_SchoolEmailVerifiedBy",
                table: "students",
                column: "SchoolEmailVerifiedBy",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_students_users_SchoolEmailVerifiedBy",
                table: "students");

            migrationBuilder.DropTable(
                name: "email_password_reset_otps");

            migrationBuilder.DropIndex(
                name: "ix_students_school_email",
                table: "students");

            migrationBuilder.DropIndex(
                name: "IX_students_SchoolEmailVerifiedBy",
                table: "students");

            migrationBuilder.DropCheckConstraint(
                name: "ck_students_school_email_verified",
                table: "students");

            migrationBuilder.DropColumn(
                name: "SchoolEmailVerifiedAt",
                table: "students");

            migrationBuilder.DropColumn(
                name: "SchoolEmailVerifiedBy",
                table: "students");
        }
    }
}
