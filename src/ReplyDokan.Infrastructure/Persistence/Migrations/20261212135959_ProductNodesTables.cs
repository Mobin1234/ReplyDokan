using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReplyDokan.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductNodesTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Version",
                table: "Products",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductNodes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    ParentId = table.Column<long>(type: "bigint", nullable: true),
                    LevelName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Depth = table.Column<byte>(type: "tinyint", nullable: false),
                    Path = table.Column<string>(type: "varchar(400)", unicode: false, maxLength: 400, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    StockQty = table.Column<int>(type: "int", nullable: true),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false),
                    Sku = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsLeaf = table.Column<bool>(type: "bit", nullable: false),
                    EffectivePrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    EffectiveAvailable = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductNodes", x => x.Id);
                    table.CheckConstraint("CK_ProductNodes_Price", "[Price] IS NULL OR [Price] >= 0");
                    table.CheckConstraint("CK_ProductNodes_Root", "([ParentId] IS NULL AND [Depth] = 0) OR ([ParentId] IS NOT NULL AND [Depth] > 0)");
                    table.CheckConstraint("CK_ProductNodes_StockQty", "[StockQty] IS NULL OR [StockQty] >= 0");
                    table.ForeignKey(
                        name: "FK_ProductNodes_ProductNodes_ParentId",
                        column: x => x.ParentId,
                        principalTable: "ProductNodes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductNodes_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NodeAttributes",
                columns: table => new
                {
                    NodeId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NodeAttributes", x => new { x.NodeId, x.Name });
                    table.ForeignKey(
                        name: "FK_NodeAttributes_ProductNodes_NodeId",
                        column: x => x.NodeId,
                        principalTable: "ProductNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NodeAttributes_TenantId",
                table: "NodeAttributes",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_NodeAttributes_TenantId_Name_Value",
                table: "NodeAttributes",
                columns: new[] { "TenantId", "Name", "Value" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductNodes_ParentId_Name",
                table: "ProductNodes",
                columns: new[] { "ParentId", "Name" },
                unique: true,
                filter: "[ParentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductNodes_ProductId_ParentId_SortOrder",
                table: "ProductNodes",
                columns: new[] { "ProductId", "ParentId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductNodes_TenantId",
                table: "ProductNodes",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductNodes_TenantId_IsLeaf_EffectivePrice",
                table: "ProductNodes",
                columns: new[] { "TenantId", "IsLeaf", "EffectivePrice" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductNodes_TenantId_Path",
                table: "ProductNodes",
                columns: new[] { "TenantId", "Path" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NodeAttributes");

            migrationBuilder.DropTable(
                name: "ProductNodes");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Products");
        }
    }
}
