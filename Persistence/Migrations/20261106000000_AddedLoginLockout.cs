using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations;

[DbContext(typeof(ApplicationContext))]
[Migration("20261106000000_AddedLoginLockout")]
public partial class AddedLoginLockout : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "LoginFailedAttempts", table: "Users", type: "integer", nullable: false, defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "LoginLockedUntil", table: "Users", type: "timestamp with time zone", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "LoginLockedUntil", table: "Users");
        migrationBuilder.DropColumn(name: "LoginFailedAttempts", table: "Users");
    }
}
