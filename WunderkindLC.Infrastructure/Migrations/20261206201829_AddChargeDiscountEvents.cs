using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WunderkindLC.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddChargeDiscountEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChargeDiscountEvents",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    StudentId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    GroupId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Month = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    Delta = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Date = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChargeDiscountEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChargeDiscountEvents_StudentId_Month",
                table: "ChargeDiscountEvents",
                columns: new[] { "StudentId", "Month" });

            // MAVJUD chegirmalar jurnalga ko'chiriladi — har (o'quvchi, guruh, oy) bo'yicha yig'indi = qatorning hozirgi
            // chegirmasi (to'liq − sof, 0..to'liq; AppDbContext.ChargeDiscountValue bilan bir xil). Kiritilgan kuni ma'lum
            // bo'lgan yagona manba — KELGAN DARSLAR chegirmasi (LessonDiscounts.CreatedAt): oy tugagach kiritilgani
            // o'sha kun bilan yoziladi (keyingi oy maoshiga), qolgani — oyning 1-kuni (o'z oyida, avvalgidek).
            // Kech qism qator chegirmasidan oshsa (hisob keyin qayta yozilgan) — ajratilmaydi, hammasi o'z oyida.
            migrationBuilder.Sql(@"
WITH ch AS (
    SELECT c.""StudentId"", c.""GroupId"", c.""Month"",
           CASE WHEN c.""Amount"" > 0 THEN c.""Amount"" - GREATEST(0, c.""Amount"" - c.""Discount"") ELSE 0 END AS v
    FROM ""MonthlyCharges"" c
),
late AS (
    SELECT ld.""Id"", ld.""StudentId"", ld.""GroupId"", ld.""Month"", ld.""Amount"", substring(ld.""CreatedAt"", 1, 10) AS d
    FROM ""LessonDiscounts"" ld
    WHERE ld.""CancelledAt"" IS NULL AND ld.""Amount"" <> 0
      AND length(ld.""CreatedAt"") >= 10 AND substring(ld.""CreatedAt"", 1, 7) > ld.""Month""
),
late_sum AS (
    SELECT ""StudentId"", ""GroupId"", ""Month"", SUM(""Amount"") AS s FROM late GROUP BY 1, 2, 3
),
split AS (
    SELECT ch.*, COALESCE(CASE WHEN ls.s <= ch.v THEN ls.s END, 0) AS late_amt
    FROM ch LEFT JOIN late_sum ls
      ON ls.""StudentId"" = ch.""StudentId"" AND ls.""GroupId"" = ch.""GroupId"" AND ls.""Month"" = ch.""Month""
)
INSERT INTO ""ChargeDiscountEvents"" (""Id"", ""StudentId"", ""GroupId"", ""Month"", ""Delta"", ""Date"")
SELECT gen_random_uuid()::text, ""StudentId"", ""GroupId"", ""Month"", v - late_amt, ""Month"" || '-01'
FROM split WHERE v - late_amt <> 0
UNION ALL
SELECT gen_random_uuid()::text, l.""StudentId"", l.""GroupId"", l.""Month"", l.""Amount"", l.d
FROM late l JOIN split s
  ON s.""StudentId"" = l.""StudentId"" AND s.""GroupId"" = l.""GroupId"" AND s.""Month"" = l.""Month""
WHERE s.late_amt > 0;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChargeDiscountEvents");
        }
    }
}
