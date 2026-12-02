using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SouqSharm.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202150904_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "identity");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:citext", ",,");

        migrationBuilder.CreateSequence(
            name: "store_number_seq",
            schema: "identity",
            startValue: 100001L);

        migrationBuilder.CreateTable(
            name: "activity_types",
            schema: "identity",
            columns: table => new
            {
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "jsonb", nullable: false),
                requires_approval = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_activity_types", x => x.code);
            });

        migrationBuilder.CreateTable(
            name: "users",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                account_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                email = table.Column<string>(type: "citext", nullable: false),
                phone_number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                preferred_language = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                phone_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                failed_login_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                lockout_end_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                security_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                last_login_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                accepted_terms_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                terms_accepted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                modified_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "individuals",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                avatar_file_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_individuals", x => x.id);
                table.ForeignKey(
                    name: "fk_individuals_users_id",
                    column: x => x.id,
                    principalSchema: "identity",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "one_time_codes",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                purpose = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                channel = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                destination = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                code_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                failed_attempts = table.Column<int>(type: "integer", nullable: false),
                consumed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                invalidated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_one_time_codes", x => x.id);
                table.ForeignKey(
                    name: "fk_one_time_codes_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "identity",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "staff_members",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                permissions = table.Column<List<string>>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_staff_members", x => x.id);
                table.ForeignKey(
                    name: "fk_staff_members_users_id",
                    column: x => x.id,
                    principalSchema: "identity",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stores",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                store_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                store_name = table.Column<string>(type: "jsonb", nullable: false),
                owner_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                commercial_registration_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                tax_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                latitude = table.Column<double>(type: "double precision", nullable: true),
                longitude = table.Column<double>(type: "double precision", nullable: true),
                logo_file_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                cover_file_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                verification_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verified_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verified_by = table.Column<Guid>(type: "uuid", nullable: true),
                rejection_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_stores", x => x.id);
                table.ForeignKey(
                    name: "fk_stores_users_id",
                    column: x => x.id,
                    principalSchema: "identity",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "user_sessions",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                client_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                device_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                user_agent = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                security_stamp = table.Column<Guid>(type: "uuid", nullable: false),
                authenticated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                revoke_reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_sessions", x => x.id);
                table.ForeignKey(
                    name: "fk_user_sessions_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "identity",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "individual_addresses",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                label = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                area = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                street = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                building = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                latitude = table.Column<double>(type: "double precision", nullable: true),
                longitude = table.Column<double>(type: "double precision", nullable: true),
                is_default = table.Column<bool>(type: "boolean", nullable: false),
                individual_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_individual_addresses", x => x.id);
                table.ForeignKey(
                    name: "fk_individual_addresses_individuals_individual_id",
                    column: x => x.individual_id,
                    principalSchema: "identity",
                    principalTable: "individuals",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "job_seeker_profiles",
            schema: "identity",
            columns: table => new
            {
                individual_id = table.Column<Guid>(type: "uuid", nullable: false),
                headline = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                current_job_title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                bio = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                years_of_experience = table.Column<int>(type: "integer", nullable: false),
                expected_salary_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                expected_salary_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                availability = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                resume_file_key = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                is_visible_to_employers = table.Column<bool>(type: "boolean", nullable: false),
                skills = table.Column<string[]>(type: "text[]", nullable: false),
                languages = table.Column<string[]>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_job_seeker_profiles", x => x.individual_id);
                table.ForeignKey(
                    name: "fk_job_seeker_profiles_individuals_id",
                    column: x => x.individual_id,
                    principalSchema: "identity",
                    principalTable: "individuals",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "store_activities",
            schema: "identity",
            columns: table => new
            {
                activity_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                profile_completed = table.Column<bool>(type: "boolean", nullable: false),
                added_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                approved_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                rejection_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_store_activities", x => new { x.store_id, x.activity_code });
                table.ForeignKey(
                    name: "fk_store_activities_activity_types_activity_code",
                    column: x => x.activity_code,
                    principalSchema: "identity",
                    principalTable: "activity_types",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_store_activities_stores_store_id",
                    column: x => x.store_id,
                    principalSchema: "identity",
                    principalTable: "stores",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "refresh_tokens",
            schema: "identity",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                issued_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                used_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                replaced_by_token_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_refresh_tokens", x => x.id);
                table.ForeignKey(
                    name: "fk_refresh_tokens_sessions_session_id",
                    column: x => x.session_id,
                    principalSchema: "identity",
                    principalTable: "user_sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            schema: "identity",
            table: "activity_types",
            columns: new[] { "code", "is_active", "name", "requires_approval", "sort_order" },
            values: new object[,]
            {
                { "hotel", true, "{\"en\":\"Hotel\",\"ar\":\"\\u0641\\u0646\\u062F\\u0642\",\"ru\":\"\\u041E\\u0442\\u0435\\u043B\\u044C\"}", true, 5 },
                { "rentals", true, "{\"en\":\"Rentals\",\"ar\":\"\\u062A\\u0623\\u062C\\u064A\\u0631\",\"ru\":\"\\u0410\\u0440\\u0435\\u043D\\u0434\\u0430\"}", true, 4 },
                { "restaurant", true, "{\"en\":\"Restaurant\",\"ar\":\"\\u0645\\u0637\\u0639\\u0645\",\"ru\":\"\\u0420\\u0435\\u0441\\u0442\\u043E\\u0440\\u0430\\u043D\"}", true, 2 },
                { "retail", true, "{\"en\":\"Retail\",\"ar\":\"\\u062A\\u062C\\u0627\\u0631\\u0629 \\u062A\\u062C\\u0632\\u0626\\u0629\",\"ru\":\"\\u0420\\u043E\\u0437\\u043D\\u0438\\u0447\\u043D\\u0430\\u044F \\u0442\\u043E\\u0440\\u0433\\u043E\\u0432\\u043B\\u044F\"}", true, 1 },
                { "services", true, "{\"en\":\"Services\",\"ar\":\"\\u062E\\u062F\\u0645\\u0627\\u062A\",\"ru\":\"\\u0423\\u0441\\u043B\\u0443\\u0433\\u0438\"}", true, 3 },
                { "tours", true, "{\"en\":\"Tours\",\"ar\":\"\\u0631\\u062D\\u0644\\u0627\\u062A \\u0633\\u064A\\u0627\\u062D\\u064A\\u0629\",\"ru\":\"\\u0422\\u0443\\u0440\\u044B\"}", true, 6 }
            });

        migrationBuilder.CreateIndex(
            name: "ix_individual_addresses_individual_id",
            schema: "identity",
            table: "individual_addresses",
            column: "individual_id");

        migrationBuilder.CreateIndex(
            name: "ix_job_seeker_profiles_is_visible_to_employers",
            schema: "identity",
            table: "job_seeker_profiles",
            column: "is_visible_to_employers",
            filter: "is_visible_to_employers = true");

        migrationBuilder.CreateIndex(
            name: "ix_one_time_codes_destination_purpose_created_at_utc",
            schema: "identity",
            table: "one_time_codes",
            columns: new[] { "destination", "purpose", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_one_time_codes_user_id_purpose_created_at_utc",
            schema: "identity",
            table: "one_time_codes",
            columns: new[] { "user_id", "purpose", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_refresh_tokens_session_id",
            schema: "identity",
            table: "refresh_tokens",
            column: "session_id");

        migrationBuilder.CreateIndex(
            name: "ux_refresh_tokens_token_hash",
            schema: "identity",
            table: "refresh_tokens",
            column: "token_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_store_activities_activity_code_status",
            schema: "identity",
            table: "store_activities",
            columns: new[] { "activity_code", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_stores_verification_status_submitted_at_utc",
            schema: "identity",
            table: "stores",
            columns: new[] { "verification_status", "submitted_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ux_stores_store_number",
            schema: "identity",
            table: "stores",
            column: "store_number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_user_sessions_user_id_revoked_at_utc_expires_at_utc",
            schema: "identity",
            table: "user_sessions",
            columns: new[] { "user_id", "revoked_at_utc", "expires_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_users_account_type_status",
            schema: "identity",
            table: "users",
            columns: new[] { "account_type", "status" });

        migrationBuilder.CreateIndex(
            name: "ux_users_email",
            schema: "identity",
            table: "users",
            column: "email",
            unique: true,
            filter: "is_deleted = false");

        migrationBuilder.CreateIndex(
            name: "ux_users_phone_number",
            schema: "identity",
            table: "users",
            column: "phone_number",
            unique: true,
            filter: "is_deleted = false");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "individual_addresses",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "job_seeker_profiles",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "one_time_codes",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "refresh_tokens",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "staff_members",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "store_activities",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "individuals",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "user_sessions",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "activity_types",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "stores",
            schema: "identity");

        migrationBuilder.DropTable(
            name: "users",
            schema: "identity");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:citext", ",,");

        migrationBuilder.DropSequence(
            name: "store_number_seq",
            schema: "identity");
    }
}
