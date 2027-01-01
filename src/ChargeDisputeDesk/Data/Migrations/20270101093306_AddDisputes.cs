using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ChargeDisputeDesk.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDisputes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Disputes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Merchant = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ChargeDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AmountIls = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FirstApproverId = table.Column<Guid>(type: "uuid", nullable: true),
                    SecondApproverId = table.Column<Guid>(type: "uuid", nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Disputes", x => x.Id);
                    table.CheckConstraint("CK_Disputes_ApprovedHasApprovers", " \"Status\" <> 'Approved' OR (\"FirstApproverId\" IS NOT NULL AND (\"AmountIls\" <= 5000 OR \"SecondApproverId\" IS NOT NULL)) ");
                    table.CheckConstraint("CK_Disputes_PositiveAmount", " \"AmountIls\" > 0 ");
                    table.CheckConstraint("CK_Disputes_RejectedHasReason", " \"Status\" <> 'Rejected' OR \"RejectionReason\" IS NOT NULL ");
                    table.CheckConstraint("CK_Disputes_TwoDifferentApprovers", " \"SecondApproverId\" IS NULL OR (\"FirstApproverId\" IS NOT NULL AND \"SecondApproverId\" <> \"FirstApproverId\") ");
                    table.ForeignKey(
                        name: "FK_Disputes_Users_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Disputes_Users_FirstApproverId",
                        column: x => x.FirstApproverId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Disputes_Users_SecondApproverId",
                        column: x => x.SecondApproverId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DisputeStatusChange",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DisputeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    OldStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NewStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DisputeStatusChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DisputeStatusChange_Disputes_DisputeId",
                        column: x => x.DisputeId,
                        principalTable: "Disputes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DisputeStatusChange_Users_ChangedById",
                        column: x => x.ChangedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Disputes_CustomerId",
                table: "Disputes",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_Disputes_FirstApproverId",
                table: "Disputes",
                column: "FirstApproverId");

            migrationBuilder.CreateIndex(
                name: "IX_Disputes_SecondApproverId",
                table: "Disputes",
                column: "SecondApproverId");

            migrationBuilder.CreateIndex(
                name: "IX_Disputes_Status",
                table: "Disputes",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_DisputeStatusChange_ChangedById",
                table: "DisputeStatusChange",
                column: "ChangedById");

            migrationBuilder.CreateIndex(
                name: "IX_DisputeStatusChange_DisputeId",
                table: "DisputeStatusChange",
                column: "DisputeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DisputeStatusChange");

            migrationBuilder.DropTable(
                name: "Disputes");
        }
    }
}
