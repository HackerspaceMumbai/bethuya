using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hackmum.Bethuya.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SessionSpeakerCollection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Speakers",
                table: "AgendaSessions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM "AgendaSessions"
                        WHERE (NULLIF(btrim("Speaker", U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000'), '') IS NULL AND
                               (NULLIF(btrim("SpeakerGitHubHandle"), '') IS NOT NULL OR
                                NULLIF(btrim("SpeakerTwitterHandle"), '') IS NOT NULL OR
                                NULLIF(btrim("SpeakerAvatarUrl"), '') IS NOT NULL))
                           OR (NULLIF(ltrim(btrim("SpeakerGitHubHandle"), '@'), '') IS NOT NULL AND
                               (length(ltrim(btrim("SpeakerGitHubHandle"), '@')) > 39 OR
                                ltrim(btrim("SpeakerGitHubHandle"), '@') !~ '^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$'))
                    ) THEN
                        RAISE EXCEPTION 'Repair legacy speaker names or GitHub handles before migrating session speakers.';
                    END IF;
                END $$;
                UPDATE "AgendaSessions"
                SET "Speakers" = CASE
                    WHEN NULLIF(btrim("Speaker", U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000'), '') IS NULL THEN '[]'::jsonb
                    ELSE jsonb_build_array(jsonb_build_object(
                        'Name', "Speaker",
                        'github', NULLIF(ltrim(btrim("SpeakerGitHubHandle"), '@'), ''),
                        'TwitterHandle', "SpeakerTwitterHandle",
                        'AvatarUrl', "SpeakerAvatarUrl"))
                END;
                """);

            migrationBuilder.DropColumn(
                name: "Speaker",
                table: "AgendaSessions");

            migrationBuilder.DropColumn(
                name: "SpeakerAvatarUrl",
                table: "AgendaSessions");

            migrationBuilder.DropColumn(
                name: "SpeakerGitHubHandle",
                table: "AgendaSessions");

            migrationBuilder.DropColumn(
                name: "SpeakerTwitterHandle",
                table: "AgendaSessions");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Speaker",
                table: "AgendaSessions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpeakerAvatarUrl",
                table: "AgendaSessions",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpeakerGitHubHandle",
                table: "AgendaSessions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpeakerTwitterHandle",
                table: "AgendaSessions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "AgendaSessions" WHERE jsonb_array_length("Speakers") > 1) THEN
                        RAISE EXCEPTION 'Cannot downgrade sessions with multiple speakers without losing data.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "AgendaSessions" WHERE COALESCE("Speakers"->0->>'Role', '') <> '') THEN
                        RAISE EXCEPTION 'Cannot downgrade sessions with speaker roles without losing data.';
                    END IF;
                END $$;
                UPDATE "AgendaSessions" SET
                    "Speaker" = "Speakers"->0->>'Name',
                    "SpeakerGitHubHandle" = "Speakers"->0->>'github',
                    "SpeakerTwitterHandle" = "Speakers"->0->>'TwitterHandle',
                    "SpeakerAvatarUrl" = "Speakers"->0->>'AvatarUrl';
                """);
            migrationBuilder.DropColumn(name: "Speakers", table: "AgendaSessions");
        }
    }
}
