using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OlgaxBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class _002_AddValidationUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "uq_staff_availability_exceptions_exact_window",
                table: "staff_availability_exceptions",
                columns: new[] { "business_id", "staff_member_id", "exception_type", "start_at", "end_at" },
                unique: true);

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX uq_services_business_id_normalized_name ON services (business_id, lower(btrim(name)));");

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX uq_staff_members_business_id_normalized_email ON staff_members (business_id, lower(btrim(email))) WHERE email IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS uq_services_business_id_normalized_name;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS uq_staff_members_business_id_normalized_email;");

            migrationBuilder.DropIndex(
                name: "uq_staff_availability_exceptions_exact_window",
                table: "staff_availability_exceptions");
        }
    }
}
