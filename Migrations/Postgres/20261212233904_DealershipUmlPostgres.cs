using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MotoMobiNardo.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class DealershipUmlPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The legacy commercial enquiries remain in their original table.

            migrationBuilder.DropIndex(
                name: "IX_Motorcycles_Brand_Model",
                table: "Motorcycles");

            migrationBuilder.AddColumn<string>(
                name: "InvoiceSnapshotJson",
                table: "Sales",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Motorcycles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLegacyUsedLot",
                table: "Motorcycles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MileageKm",
                table: "Motorcycles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModeleMotoId",
                table: "Motorcycles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "Revision",
                table: "Motorcycles",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "HistoryCodeExpiresAtUtc",
                table: "Customers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HistoryCodeHash",
                table: "Customers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MergedIntoClientId",
                table: "Customers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Revision",
                table: "Customers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "ClientId",
                table: "CustomerInquiries",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ConsentToContact",
                table: "CustomerInquiries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PreviousStatus",
                table: "CustomerInquiries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Revision",
                table: "CustomerInquiries",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "AccountType",
                table: "AspNetUsers",
                type: "character varying(21)",
                maxLength: 21,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ClientId",
                table: "AspNetUsers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "AspNetUsers",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegisteredAtUtc",
                table: "AspNetUsers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Favorites",
                columns: table => new
                {
                    AccountId = table.Column<string>(type: "text", nullable: false),
                    MotorcycleId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Favorites", x => new { x.AccountId, x.MotorcycleId });
                    table.ForeignKey(
                        name: "FK_Favorites_AspNetUsers_AccountId",
                        column: x => x.AccountId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Favorites_Motorcycles_MotorcycleId",
                        column: x => x.MotorcycleId,
                        principalTable: "Motorcycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Marques",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Marques", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ModelesMoto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    EngineCc = table.Column<int>(type: "integer", nullable: false),
                    MarqueId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelesMoto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelesMoto_Marques_MarqueId",
                        column: x => x.MarqueId,
                        principalTable: "Marques",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                UPDATE "AspNetUsers" SET "AccountType" = 'Administrateur' WHERE "AccountType" = '';
                """);
            DealershipBackfill.Catalog(migrationBuilder);
            DealershipBackfill.Requests(migrationBuilder);

            migrationBuilder.AlterColumn<string>(
                name: "Model",
                table: "Motorcycles",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<int>(
                name: "EngineCc",
                table: "Motorcycles",
                type: "integer",
                nullable: false,
                defaultValue: 125,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<string>(
                name: "Brand",
                table: "Motorcycles",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60);

            migrationBuilder.CreateIndex(
                name: "IX_Motorcycles_ModeleMotoId",
                table: "Motorcycles",
                column: "ModeleMotoId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Motorcycles_Stock",
                table: "Motorcycles",
                sql: "\"Stock\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Motorcycles_UsedStock",
                table: "Motorcycles",
                sql: "\"Condition\" <> 'Occasion' OR \"IsLegacyUsedLot\" OR \"Stock\" <= 1");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_HistoryCodeHash",
                table: "Customers",
                column: "HistoryCodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_MergedIntoClientId",
                table: "Customers",
                column: "MergedIntoClientId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerInquiries_ClientId",
                table: "CustomerInquiries",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_ClientId",
                table: "AspNetUsers",
                column: "ClientId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_Client",
                table: "AspNetUsers",
                sql: "\"AccountType\" <> 'CompteClient' OR \"ClientId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Favorites_MotorcycleId",
                table: "Favorites",
                column: "MotorcycleId");

            migrationBuilder.CreateIndex(
                name: "IX_Marques_Name",
                table: "Marques",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelesMoto_MarqueId_Name_EngineCc",
                table: "ModelesMoto",
                columns: new[] { "MarqueId", "Name", "EngineCc" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_Customers_ClientId",
                table: "AspNetUsers",
                column: "ClientId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerInquiries_Customers_ClientId",
                table: "CustomerInquiries",
                column: "ClientId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_Customers_MergedIntoClientId",
                table: "Customers",
                column: "MergedIntoClientId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Motorcycles_ModelesMoto_ModeleMotoId",
                table: "Motorcycles",
                column: "ModeleMotoId",
                principalTable: "ModelesMoto",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
            => throw new NotSupportedException("Restaurez une sauvegarde antérieure pour revenir à l’ancien schéma.");
    }
}
