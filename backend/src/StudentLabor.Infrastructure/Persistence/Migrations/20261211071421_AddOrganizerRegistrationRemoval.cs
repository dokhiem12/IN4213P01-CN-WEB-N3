using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizerRegistrationRemoval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RemovalReason",
                table: "labor_registrations",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RemovedBy",
                table: "labor_registrations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_labor_registrations_RemovedBy",
                table: "labor_registrations",
                column: "RemovedBy");

            migrationBuilder.AddCheckConstraint(
                name: "ck_registrations_removal",
                table: "labor_registrations",
                sql: "(\"RemovedBy\" IS NULL) = (\"RemovalReason\" IS NULL)\nAND (\"RemovedBy\" IS NULL OR \"Status\" = 'Cancelled')");

            migrationBuilder.AddForeignKey(
                name: "FK_labor_registrations_users_RemovedBy",
                table: "labor_registrations",
                column: "RemovedBy",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_labor_registrations_users_RemovedBy",
                table: "labor_registrations");

            migrationBuilder.DropIndex(
                name: "IX_labor_registrations_RemovedBy",
                table: "labor_registrations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_registrations_removal",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "RemovalReason",
                table: "labor_registrations");

            migrationBuilder.DropColumn(
                name: "RemovedBy",
                table: "labor_registrations");
        }
    }
}
