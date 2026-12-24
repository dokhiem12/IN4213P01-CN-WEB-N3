using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQrAttendanceGpsSoftCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AllowedRadiusMeters",
                table: "labor_activities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "labor_activities",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "labor_activities",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckInAccuracyMeters",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckInDistanceMeters",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckInLatitude",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckInLocationStatus",
                table: "attendance",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckInLongitude",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckOutAccuracyMeters",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckOutDistanceMeters",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckOutLatitude",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CheckOutLocationStatus",
                table: "attendance",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "CheckOutLongitude",
                table: "attendance",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_activities_gps",
                table: "labor_activities",
                sql: "(\"Latitude\" IS NULL) = (\"Longitude\" IS NULL)\nAND (\"Latitude\" IS NULL OR (\"Latitude\" BETWEEN -90 AND 90 AND \"Longitude\" BETWEEN -180 AND 180))\nAND (\"AllowedRadiusMeters\" IS NULL OR (\"Latitude\" IS NOT NULL AND \"AllowedRadiusMeters\" > 0))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_attendance_checkin_gps",
                table: "attendance",
                sql: "(\"CheckInLatitude\" IS NULL) = (\"CheckInLongitude\" IS NULL)\nAND (\"CheckInLatitude\" IS NULL OR (\"CheckInLatitude\" BETWEEN -90 AND 90 AND \"CheckInLongitude\" BETWEEN -180 AND 180))\nAND (\"CheckInAccuracyMeters\" IS NULL OR \"CheckInAccuracyMeters\" >= 0)\nAND (\"CheckInDistanceMeters\" IS NULL OR \"CheckInDistanceMeters\" >= 0)\nAND (\"CheckInLocationStatus\" IS NULL OR \"CheckInLocationStatus\" IN ('Verified','OutOfRange','Unavailable','NotConfigured'))\nAND (\"CheckedInAt\" IS NOT NULL OR (\"CheckInLatitude\" IS NULL AND \"CheckInLongitude\" IS NULL AND \"CheckInAccuracyMeters\" IS NULL AND \"CheckInDistanceMeters\" IS NULL AND \"CheckInLocationStatus\" IS NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_attendance_checkout_gps",
                table: "attendance",
                sql: "(\"CheckOutLatitude\" IS NULL) = (\"CheckOutLongitude\" IS NULL)\nAND (\"CheckOutLatitude\" IS NULL OR (\"CheckOutLatitude\" BETWEEN -90 AND 90 AND \"CheckOutLongitude\" BETWEEN -180 AND 180))\nAND (\"CheckOutAccuracyMeters\" IS NULL OR \"CheckOutAccuracyMeters\" >= 0)\nAND (\"CheckOutDistanceMeters\" IS NULL OR \"CheckOutDistanceMeters\" >= 0)\nAND (\"CheckOutLocationStatus\" IS NULL OR \"CheckOutLocationStatus\" IN ('Verified','OutOfRange','Unavailable','NotConfigured'))\nAND (\"CheckedOutAt\" IS NOT NULL OR (\"CheckOutLatitude\" IS NULL AND \"CheckOutLongitude\" IS NULL AND \"CheckOutAccuracyMeters\" IS NULL AND \"CheckOutDistanceMeters\" IS NULL AND \"CheckOutLocationStatus\" IS NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_activities_gps",
                table: "labor_activities");

            migrationBuilder.DropCheckConstraint(
                name: "ck_attendance_checkin_gps",
                table: "attendance");

            migrationBuilder.DropCheckConstraint(
                name: "ck_attendance_checkout_gps",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "AllowedRadiusMeters",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "labor_activities");

            migrationBuilder.DropColumn(
                name: "CheckInAccuracyMeters",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckInDistanceMeters",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckInLatitude",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckInLocationStatus",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckInLongitude",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckOutAccuracyMeters",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckOutDistanceMeters",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckOutLatitude",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckOutLocationStatus",
                table: "attendance");

            migrationBuilder.DropColumn(
                name: "CheckOutLongitude",
                table: "attendance");
        }
    }
}
