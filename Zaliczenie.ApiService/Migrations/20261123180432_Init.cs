using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Zaliczenie.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "base_stations",
                columns: table => new
                {
                    id = table
                        .Column<int>(type: "integer", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    code = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    altitude_m = table.Column<float>(type: "real", nullable: true),
                    address = table.Column<string>(
                        type: "character varying(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    installed_at = table.Column<DateOnly>(type: "date", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_base_stations", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    identity_provider = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    external_subject = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    role = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    display_name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    email = table.Column<string>(
                        type: "character varying(255)",
                        maxLength: 255,
                        nullable: true
                    ),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    last_login_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "iot_devices",
                columns: table => new
                {
                    id = table
                        .Column<int>(type: "integer", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    base_station_id = table.Column<int>(type: "integer", nullable: false),
                    device_type = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    manufacturer = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    model = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    serial_number = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    driver_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    driver_version = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    firmware_version = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    encryption_key_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    last_seen_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_iot_devices", x => x.id);
                    table.ForeignKey(
                        name: "fk_iot_devices_base_stations_base_station_id",
                        column: x => x.base_station_id,
                        principalTable: "base_stations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    entity_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    entity_id = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    occurred_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    ip_address = table.Column<IPAddress>(type: "inet", nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_log_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "incidents",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    case_number = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    threat_level = table.Column<short>(type: "smallint", nullable: true),
                    opened_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    opened_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    closed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closing_summary = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_incidents", x => x.id);
                    table.CheckConstraint(
                        "ck_incidents_closed",
                        "(status = 'Closed') = (closed_at IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "ck_incidents_threat_level",
                        "threat_level BETWEEN 0 AND 4"
                    );
                    table.ForeignKey(
                        name: "fk_incidents_users_closed_by_id",
                        column: x => x.closed_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_incidents_users_opened_by_id",
                        column: x => x.opened_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "device_health_reports",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    tested_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    power_ok = table.Column<bool>(type: "boolean", nullable: true),
                    temperature_c = table.Column<float>(type: "real", nullable: true),
                    latency_ms = table.Column<int>(type: "integer", nullable: true),
                    error_code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    details = table.Column<string>(type: "jsonb", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_device_health_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_device_health_reports_iot_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "iot_devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "sensor_data_segments",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    ended_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    storage_uri = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    encryption_algo = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    encryption_key_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    sha256 = table.Column<string>(
                        type: "character(64)",
                        fixedLength: true,
                        maxLength: 64,
                        nullable: false
                    ),
                    size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sensor_data_segments", x => x.id);
                    table.CheckConstraint("ck_segments_time", "ended_at >= started_at");
                    table.ForeignKey(
                        name: "fk_sensor_data_segments_iot_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "iot_devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "reports",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_id = table.Column<long>(type: "bigint", nullable: true),
                    reported_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    received_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    gps_accuracy_m = table.Column<float>(type: "real", nullable: true),
                    device_heading_deg = table.Column<float>(type: "real", nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    device_info = table.Column<string>(type: "jsonb", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reports", x => x.id);
                    table.CheckConstraint(
                        "ck_reports_heading",
                        "device_heading_deg BETWEEN 0 AND 360"
                    );
                    table.CheckConstraint("ck_reports_lat", "latitude BETWEEN -90 AND 90");
                    table.CheckConstraint("ck_reports_lon", "longitude BETWEEN -180 AND 180");
                    table.ForeignKey(
                        name: "fk_reports_incidents_incident_id",
                        column: x => x.incident_id,
                        principalTable: "incidents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_reports_users_reporter_id",
                        column: x => x.reporter_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "tracked_objects",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    incident_id = table.Column<long>(type: "bigint", nullable: true),
                    object_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    current_threat_level = table.Column<short>(type: "smallint", nullable: true),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    first_seen_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    last_seen_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tracked_objects", x => x.id);
                    table.CheckConstraint(
                        "ck_tracked_threat_level",
                        "current_threat_level BETWEEN 0 AND 4"
                    );
                    table.ForeignKey(
                        name: "fk_tracked_objects_incidents_incident_id",
                        column: x => x.incident_id,
                        principalTable: "incidents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "sensor_detections",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    device_id = table.Column<int>(type: "integer", nullable: false),
                    segment_id = table.Column<long>(type: "bigint", nullable: true),
                    detected_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    latitude = table.Column<double>(type: "double precision", nullable: true),
                    longitude = table.Column<double>(type: "double precision", nullable: true),
                    altitude_m = table.Column<float>(type: "real", nullable: true),
                    distance_m = table.Column<float>(type: "real", nullable: true),
                    bearing_deg = table.Column<float>(type: "real", nullable: true),
                    speed_mps = table.Column<float>(type: "real", nullable: true),
                    confidence = table.Column<float>(type: "real", nullable: true),
                    raw = table.Column<string>(type: "jsonb", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sensor_detections", x => x.id);
                    table.CheckConstraint("ck_detections_confidence", "confidence BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "fk_sensor_detections_iot_devices_device_id",
                        column: x => x.device_id,
                        principalTable: "iot_devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_sensor_detections_sensor_data_segments_segment_id",
                        column: x => x.segment_id,
                        principalTable: "sensor_data_segments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "decisions",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    incident_id = table.Column<long>(type: "bigint", nullable: false),
                    report_id = table.Column<long>(type: "bigint", nullable: true),
                    operator_id = table.Column<Guid>(type: "uuid", nullable: false),
                    decision_type = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    justification = table.Column<string>(type: "text", nullable: false),
                    decided_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_decisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_decisions_incidents_incident_id",
                        column: x => x.incident_id,
                        principalTable: "incidents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_decisions_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_decisions_users_operator_id",
                        column: x => x.operator_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "media_files",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    report_id = table.Column<long>(type: "bigint", nullable: true),
                    segment_id = table.Column<long>(type: "bigint", nullable: true),
                    media_type = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    mime_type = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    storage_uri = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    thumbnail_uri = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    duration_s = table.Column<float>(type: "real", nullable: true),
                    sha256 = table.Column<string>(
                        type: "character(64)",
                        fixedLength: true,
                        maxLength: 64,
                        nullable: false
                    ),
                    encryption_key_id = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    captured_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    uploaded_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_files", x => x.id);
                    table.CheckConstraint(
                        "ck_media_source",
                        "report_id IS NOT NULL OR segment_id IS NOT NULL"
                    );
                    table.ForeignKey(
                        name: "fk_media_files_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "fk_media_files_sensor_data_segments_segment_id",
                        column: x => x.segment_id,
                        principalTable: "sensor_data_segments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "report_status_history",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    report_id = table.Column<long>(type: "bigint", nullable: false),
                    old_status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: true
                    ),
                    new_status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    changed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    comment = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_report_status_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_report_status_history_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "fk_report_status_history_users_changed_by_id",
                        column: x => x.changed_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "classifications",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    tracked_object_id = table.Column<long>(type: "bigint", nullable: true),
                    report_id = table.Column<long>(type: "bigint", nullable: true),
                    threat_level = table.Column<short>(type: "smallint", nullable: false),
                    object_type = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    source = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    ai_model_name = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ai_model_version = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    confidence = table.Column<float>(type: "real", nullable: true),
                    officer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    based_on_ai_id = table.Column<long>(type: "bigint", nullable: true),
                    justification = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_classifications", x => x.id);
                    table.CheckConstraint(
                        "ck_classifications_source",
                        "(source = 'Ai' AND ai_model_name IS NOT NULL) OR (source = 'Officer' AND officer_id IS NOT NULL)"
                    );
                    table.CheckConstraint(
                        "ck_classifications_target",
                        "tracked_object_id IS NOT NULL OR report_id IS NOT NULL"
                    );
                    table.CheckConstraint(
                        "ck_classifications_threat_level",
                        "threat_level BETWEEN 0 AND 4"
                    );
                    table.ForeignKey(
                        name: "fk_classifications_classifications_based_on_ai_id",
                        column: x => x.based_on_ai_id,
                        principalTable: "classifications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_classifications_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_classifications_tracked_objects_tracked_object_id",
                        column: x => x.tracked_object_id,
                        principalTable: "tracked_objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_classifications_users_officer_id",
                        column: x => x.officer_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "track_points",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    tracked_object_id = table.Column<long>(type: "bigint", nullable: false),
                    observed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    altitude_m = table.Column<float>(type: "real", nullable: true),
                    speed_mps = table.Column<float>(type: "real", nullable: true),
                    heading_deg = table.Column<float>(type: "real", nullable: true),
                    detection_id = table.Column<long>(type: "bigint", nullable: true),
                    report_id = table.Column<long>(type: "bigint", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_track_points", x => x.id);
                    table.CheckConstraint(
                        "ck_track_points_source",
                        "detection_id IS NOT NULL OR report_id IS NOT NULL"
                    );
                    table.ForeignKey(
                        name: "fk_track_points_reports_report_id",
                        column: x => x.report_id,
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_track_points_sensor_detections_detection_id",
                        column: x => x.detection_id,
                        principalTable: "sensor_detections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_track_points_tracked_objects_tracked_object_id",
                        column: x => x.tracked_object_id,
                        principalTable: "tracked_objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "field_verifications",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    incident_id = table.Column<long>(type: "bigint", nullable: false),
                    decision_id = table.Column<long>(type: "bigint", nullable: false),
                    assigned_unit = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    ordered_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    arrived_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    completed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    result = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: true
                    ),
                    notes = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_field_verifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_field_verifications_decisions_decision_id",
                        column: x => x.decision_id,
                        principalTable: "decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_field_verifications_incidents_incident_id",
                        column: x => x.incident_id,
                        principalTable: "incidents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "neutralization_plans",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    incident_id = table.Column<long>(type: "bigint", nullable: false),
                    tracked_object_id = table.Column<long>(type: "bigint", nullable: false),
                    method = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    parameters = table.Column<string>(type: "jsonb", nullable: true),
                    safe_zone_lat = table.Column<double>(type: "double precision", nullable: true),
                    safe_zone_lon = table.Column<double>(type: "double precision", nullable: true),
                    safe_zone_radius_m = table.Column<float>(type: "real", nullable: true),
                    risk_assessment = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    prepared_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approval_decision_id = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    executed_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_neutralization_plans", x => x.id);
                    table.ForeignKey(
                        name: "fk_neutralization_plans_decisions_approval_decision_id",
                        column: x => x.approval_decision_id,
                        principalTable: "decisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_neutralization_plans_incidents_incident_id",
                        column: x => x.incident_id,
                        principalTable: "incidents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_neutralization_plans_tracked_objects_tracked_object_id",
                        column: x => x.tracked_object_id,
                        principalTable: "tracked_objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_neutralization_plans_users_approved_by_id",
                        column: x => x.approved_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_neutralization_plans_users_prepared_by_id",
                        column: x => x.prepared_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "alerts",
                columns: table => new
                {
                    id = table
                        .Column<long>(type: "bigint", nullable: false)
                        .Annotation(
                            "Npgsql:ValueGenerationStrategy",
                            NpgsqlValueGenerationStrategy.IdentityByDefaultColumn
                        ),
                    incident_id = table.Column<long>(type: "bigint", nullable: true),
                    tracked_object_id = table.Column<long>(type: "bigint", nullable: true),
                    classification_id = table.Column<long>(type: "bigint", nullable: false),
                    threat_level = table.Column<short>(type: "smallint", nullable: false),
                    status = table.Column<string>(
                        type: "character varying(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false,
                        defaultValueSql: "now()"
                    ),
                    acknowledged_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    acknowledged_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    resolved_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alerts", x => x.id);
                    table.CheckConstraint("ck_alerts_threat_level", "threat_level BETWEEN 3 AND 4");
                    table.ForeignKey(
                        name: "fk_alerts_classifications_classification_id",
                        column: x => x.classification_id,
                        principalTable: "classifications",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_alerts_incidents_incident_id",
                        column: x => x.incident_id,
                        principalTable: "incidents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_alerts_tracked_objects_tracked_object_id",
                        column: x => x.tracked_object_id,
                        principalTable: "tracked_objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "fk_alerts_users_acknowledged_by_id",
                        column: x => x.acknowledged_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "ix_alerts_acknowledged_by_id",
                table: "alerts",
                column: "acknowledged_by_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_alerts_classification_id",
                table: "alerts",
                column: "classification_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_alerts_incident_id",
                table: "alerts",
                column: "incident_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_alerts_status_created_at",
                table: "alerts",
                columns: new[] { "status", "created_at" },
                descending: new[] { false, true },
                filter: "status IN ('New', 'Acknowledged')"
            );

            migrationBuilder.CreateIndex(
                name: "ix_alerts_tracked_object_id",
                table: "alerts",
                column: "tracked_object_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_entity_type_entity_id",
                table: "audit_log",
                columns: new[] { "entity_type", "entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_user_id",
                table: "audit_log",
                column: "user_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_base_stations_code",
                table: "base_stations",
                column: "code",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_classifications_based_on_ai_id",
                table: "classifications",
                column: "based_on_ai_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_classifications_officer_id",
                table: "classifications",
                column: "officer_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_classifications_report_id",
                table: "classifications",
                column: "report_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_classifications_tracked_object_id",
                table: "classifications",
                column: "tracked_object_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_decisions_incident_id",
                table: "decisions",
                column: "incident_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_decisions_operator_id",
                table: "decisions",
                column: "operator_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_decisions_report_id",
                table: "decisions",
                column: "report_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_device_health_reports_device_id_tested_at",
                table: "device_health_reports",
                columns: new[] { "device_id", "tested_at" },
                descending: new[] { false, true }
            );

            migrationBuilder.CreateIndex(
                name: "ix_field_verifications_decision_id",
                table: "field_verifications",
                column: "decision_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_field_verifications_incident_id",
                table: "field_verifications",
                column: "incident_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_incidents_case_number",
                table: "incidents",
                column: "case_number",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_incidents_closed_by_id",
                table: "incidents",
                column: "closed_by_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_incidents_opened_by_id",
                table: "incidents",
                column: "opened_by_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_iot_devices_base_station_id",
                table: "iot_devices",
                column: "base_station_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_iot_devices_serial_number",
                table: "iot_devices",
                column: "serial_number",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_media_files_report_id",
                table: "media_files",
                column: "report_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_media_files_segment_id",
                table: "media_files",
                column: "segment_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_neutralization_plans_approval_decision_id",
                table: "neutralization_plans",
                column: "approval_decision_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_neutralization_plans_approved_by_id",
                table: "neutralization_plans",
                column: "approved_by_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_neutralization_plans_incident_id",
                table: "neutralization_plans",
                column: "incident_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_neutralization_plans_prepared_by_id",
                table: "neutralization_plans",
                column: "prepared_by_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_neutralization_plans_tracked_object_id",
                table: "neutralization_plans",
                column: "tracked_object_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_report_status_history_changed_by_id",
                table: "report_status_history",
                column: "changed_by_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_report_status_history_report_id",
                table: "report_status_history",
                column: "report_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_reports_incident_id",
                table: "reports",
                column: "incident_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_reports_latitude_longitude",
                table: "reports",
                columns: new[] { "latitude", "longitude" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_reports_reporter_id_reported_at",
                table: "reports",
                columns: new[] { "reporter_id", "reported_at" },
                descending: new[] { false, true }
            );

            migrationBuilder.CreateIndex(
                name: "ix_reports_status_received_at",
                table: "reports",
                columns: new[] { "status", "received_at" },
                descending: new[] { false, true }
            );

            migrationBuilder.CreateIndex(
                name: "ix_sensor_data_segments_device_id_started_at",
                table: "sensor_data_segments",
                columns: new[] { "device_id", "started_at" },
                descending: new[] { false, true }
            );

            migrationBuilder.CreateIndex(
                name: "ix_sensor_detections_detected_at",
                table: "sensor_detections",
                column: "detected_at",
                descending: new bool[0]
            );

            migrationBuilder.CreateIndex(
                name: "ix_sensor_detections_device_id",
                table: "sensor_detections",
                column: "device_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_sensor_detections_segment_id",
                table: "sensor_detections",
                column: "segment_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_track_points_detection_id",
                table: "track_points",
                column: "detection_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_track_points_report_id",
                table: "track_points",
                column: "report_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_track_points_tracked_object_id_observed_at",
                table: "track_points",
                columns: new[] { "tracked_object_id", "observed_at" }
            );

            migrationBuilder.CreateIndex(
                name: "ix_tracked_objects_incident_id",
                table: "tracked_objects",
                column: "incident_id"
            );

            migrationBuilder.CreateIndex(
                name: "ix_users_identity_provider_external_subject",
                table: "users",
                columns: new[] { "identity_provider", "external_subject" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "alerts");

            migrationBuilder.DropTable(name: "audit_log");

            migrationBuilder.DropTable(name: "device_health_reports");

            migrationBuilder.DropTable(name: "field_verifications");

            migrationBuilder.DropTable(name: "media_files");

            migrationBuilder.DropTable(name: "neutralization_plans");

            migrationBuilder.DropTable(name: "report_status_history");

            migrationBuilder.DropTable(name: "track_points");

            migrationBuilder.DropTable(name: "classifications");

            migrationBuilder.DropTable(name: "decisions");

            migrationBuilder.DropTable(name: "sensor_detections");

            migrationBuilder.DropTable(name: "tracked_objects");

            migrationBuilder.DropTable(name: "reports");

            migrationBuilder.DropTable(name: "sensor_data_segments");

            migrationBuilder.DropTable(name: "incidents");

            migrationBuilder.DropTable(name: "iot_devices");

            migrationBuilder.DropTable(name: "users");

            migrationBuilder.DropTable(name: "base_stations");
        }
    }
}
