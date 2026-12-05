using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace APX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LeadsEventsVenuesEmailLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_events_status",
                table: "events");

            // Estados nuevos del evento. Se traducen los anteriores para que el CHECK nuevo no falle:
            // detected y verified pasan a prospect; past pasa a closed; discarded se mantiene.
            migrationBuilder.Sql("UPDATE events SET status = CASE status WHEN 'past' THEN 'closed' WHEN 'discarded' THEN 'discarded' ELSE 'prospect' END WHERE status NOT IN ('prospect', 'in_campaign', 'closed', 'discarded');");

            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "venues",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "venues",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "venues",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<string>(
                name: "campaign",
                table: "interactions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "event_id",
                table: "interactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "in_reply_to_id",
                table: "interactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sender",
                table: "interactions",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "impact",
                table: "events",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "events",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_interactions_contact_campaign_occurred_at",
                table: "interactions",
                columns: new[] { "contact_id", "campaign", "occurred_at" },
                filter: "campaign IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_interactions_event_id",
                table: "interactions",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_interactions_in_reply_to_id",
                table: "interactions",
                column: "in_reply_to_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_impact",
                table: "events",
                sql: "impact IS NULL OR impact IN ('low', 'medium', 'high')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_status",
                table: "events",
                sql: "status IN ('prospect', 'in_campaign', 'closed', 'discarded')");

            migrationBuilder.AddForeignKey(
                name: "FK_interactions_events_event_id",
                table: "interactions",
                column: "event_id",
                principalTable: "events",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_interactions_interactions_in_reply_to_id",
                table: "interactions",
                column: "in_reply_to_id",
                principalTable: "interactions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_interactions_events_event_id",
                table: "interactions");

            migrationBuilder.DropForeignKey(
                name: "FK_interactions_interactions_in_reply_to_id",
                table: "interactions");

            migrationBuilder.DropIndex(
                name: "ix_interactions_contact_campaign_occurred_at",
                table: "interactions");

            migrationBuilder.DropIndex(
                name: "ix_interactions_event_id",
                table: "interactions");

            migrationBuilder.DropIndex(
                name: "ix_interactions_in_reply_to_id",
                table: "interactions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_events_impact",
                table: "events");

            migrationBuilder.DropCheckConstraint(
                name: "ck_events_status",
                table: "events");

            migrationBuilder.Sql("UPDATE events SET status = CASE status WHEN 'closed' THEN 'past' WHEN 'discarded' THEN 'discarded' WHEN 'in_campaign' THEN 'verified' ELSE 'detected' END;");

            migrationBuilder.DropColumn(
                name: "address",
                table: "venues");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "venues");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "venues");

            migrationBuilder.DropColumn(
                name: "campaign",
                table: "interactions");

            migrationBuilder.DropColumn(
                name: "event_id",
                table: "interactions");

            migrationBuilder.DropColumn(
                name: "in_reply_to_id",
                table: "interactions");

            migrationBuilder.DropColumn(
                name: "sender",
                table: "interactions");

            migrationBuilder.DropColumn(
                name: "impact",
                table: "events");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "events");

            migrationBuilder.AddCheckConstraint(
                name: "ck_events_status",
                table: "events",
                sql: "status IN ('detected', 'verified', 'discarded', 'past')");
        }
    }
}
