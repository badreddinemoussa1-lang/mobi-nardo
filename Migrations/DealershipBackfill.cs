using Microsoft.EntityFrameworkCore.Migrations;

namespace MotoMobiNardo.Migrations;

internal static class DealershipBackfill
{
    public static void Catalog(MigrationBuilder migration) => migration.Sql("""
        INSERT INTO "Marques" ("Name")
        SELECT DISTINCT "Brand" FROM "Motorcycles";

        INSERT INTO "ModelesMoto" ("Name", "EngineCc", "MarqueId")
        SELECT DISTINCT m."Model", m."EngineCc", b."Id"
        FROM "Motorcycles" m JOIN "Marques" b ON b."Name" = m."Brand";

        UPDATE "Motorcycles"
        SET "ModeleMotoId" = (
                SELECT mdl."Id" FROM "ModelesMoto" mdl JOIN "Marques" b ON b."Id" = mdl."MarqueId"
                WHERE b."Name" = "Motorcycles"."Brand" AND mdl."Name" = "Motorcycles"."Model"
                    AND mdl."EngineCc" = "Motorcycles"."EngineCc"
            ),
            "IsLegacyUsedLot" = "Condition" = 'Occasion' AND "Stock" + (
                SELECT COALESCE(SUM(s."Quantity"), 0) FROM "Sales" s
                WHERE s."MotorcycleId" = "Motorcycles"."Id" AND NOT s."IsCancelled"
            ) > 1;
        """);

    public static void Requests(MigrationBuilder migration) => migration.Sql("""
        UPDATE "CustomerInquiries"
        SET "PreviousStatus" = "Status",
            "ConsentToContact" = TRUE,
            "Status" = CASE "Status"
                WHEN 'Contacté' THEN 'Contactée'
                WHEN 'Intéressé' THEN 'En cours'
                WHEN 'Réservé' THEN 'Contactée'
                WHEN 'Vente conclue' THEN 'Convertie'
                WHEN 'Perdu' THEN 'Clôturée'
                ELSE 'Nouvelle'
            END;
        """);
}
