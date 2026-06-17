using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SKUD.Auto.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAccessTypeFromAccessRule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Удаляем колонку AccessType, которая была убрана из модели
            migrationBuilder.DropColumn(
                name: "AccessType",
                table: "AccessRules");

            // TimeFrom стал опциональным (убран [Required])
            migrationBuilder.AlterColumn<TimeSpan>(
                name: "TimeFrom",
                table: "AccessRules",
                type: "interval",
                nullable: true,
                oldClrType: typeof(TimeSpan),
                oldType: "interval");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AccessType",
                table: "AccessRules",
                type: "integer",
                nullable: false,
                defaultValue: 2); // Both

            migrationBuilder.AlterColumn<TimeSpan>(
                name: "TimeFrom",
                table: "AccessRules",
                type: "interval",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0),
                oldClrType: typeof(TimeSpan),
                oldType: "interval",
                oldNullable: true);
        }
    }
}
