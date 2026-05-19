using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SKUD.Auto.Migrations
{
    /// <inheritdoc />
    public partial class AddNewFieldsToModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Vehicles",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DaysOfWeek",
                table: "AccessRules",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "AccessRules",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "AccessRules",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<TimeSpan>(
                name: "TimeFrom",
                table: "AccessRules",
                type: "interval",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0));

            migrationBuilder.AddColumn<TimeSpan>(
                name: "TimeTo",
                table: "AccessRules",
                type: "interval",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "DaysOfWeek",
                table: "AccessRules");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "AccessRules");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "AccessRules");

            migrationBuilder.DropColumn(
                name: "TimeFrom",
                table: "AccessRules");

            migrationBuilder.DropColumn(
                name: "TimeTo",
                table: "AccessRules");
        }
    }
}
