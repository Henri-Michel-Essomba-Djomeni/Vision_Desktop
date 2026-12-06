using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vision.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VideoClips",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlayerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    FilePath = table.Column<string>(type: "TEXT", nullable: false),
                    ThumbnailPath = table.Column<string>(type: "TEXT", nullable: true),
                    DurationSec = table.Column<double>(type: "REAL", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Source = table.Column<string>(type: "TEXT", nullable: false),
                    UploadedById = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConsentConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                    ConsentNote = table.Column<string>(type: "TEXT", nullable: true),
                    IsBestMoment = table.Column<bool>(type: "INTEGER", nullable: false),
                    ParentClipId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoClips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VideoClips_Players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "Players",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VideoClips_Users_UploadedById",
                        column: x => x.UploadedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VideoClips_VideoClips_ParentClipId",
                        column: x => x.ParentClipId,
                        principalTable: "VideoClips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "VideoMarkers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClipId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TimeSec = table.Column<double>(type: "REAL", nullable: false),
                    Type = table.Column<string>(type: "TEXT", nullable: false),
                    Note = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedById = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoMarkers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VideoMarkers_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VideoMarkers_VideoClips_ClipId",
                        column: x => x.ClipId,
                        principalTable: "VideoClips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VideoClips_ParentClipId",
                table: "VideoClips",
                column: "ParentClipId");

            migrationBuilder.CreateIndex(
                name: "IX_VideoClips_PlayerId",
                table: "VideoClips",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_VideoClips_RecordedAt",
                table: "VideoClips",
                column: "RecordedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VideoClips_UploadedById",
                table: "VideoClips",
                column: "UploadedById");

            migrationBuilder.CreateIndex(
                name: "IX_VideoMarkers_ClipId_TimeSec",
                table: "VideoMarkers",
                columns: new[] { "ClipId", "TimeSec" });

            migrationBuilder.CreateIndex(
                name: "IX_VideoMarkers_CreatedById",
                table: "VideoMarkers",
                column: "CreatedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VideoMarkers");

            migrationBuilder.DropTable(
                name: "VideoClips");
        }
    }
}
