using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentLabor.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAcademicCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "faculties",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_faculties", x => x.Id);
                    table.CheckConstraint("ck_faculties_name_not_blank", " btrim(\"Name\") <> '' ");
                });

            migrationBuilder.CreateTable(
                name: "academic_classes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacultyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_academic_classes", x => x.Id);
                    table.CheckConstraint("ck_academic_classes_name_not_blank", " btrim(\"Name\") <> '' ");
                    table.ForeignKey(
                        name: "FK_academic_classes_faculties_FacultyId",
                        column: x => x.FacultyId,
                        principalTable: "faculties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_academic_classes_faculty",
                table: "academic_classes",
                column: "FacultyId");

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX ux_faculties_name_lower
                ON faculties (lower("Name"));
                """);

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX ux_academic_classes_faculty_name_lower
                ON academic_classes ("FacultyId", lower("Name"));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_academic_classes_faculty_name_lower;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_faculties_name_lower;""");

            migrationBuilder.DropTable(
                name: "academic_classes");

            migrationBuilder.DropTable(
                name: "faculties");
        }
    }
}
