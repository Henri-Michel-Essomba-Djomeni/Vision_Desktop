using FluentAssertions;
using Vision.Application.Security;
using Vision.Domain.Enums;

namespace Vision.Tests;

public class PermissionServiceTests
{
    private readonly PermissionService _service = new();

    public static IEnumerable<object[]> RolesUnderHeadCoach =>
    [
        [UserRole.GoalkeeperCoach],
        [UserRole.DefenderCoach],
        [UserRole.MidfieldCoach],
        [UserRole.AttackerCoach],
        [UserRole.FitnessCoach],
        [UserRole.Scout],
        [UserRole.Analyst]
    ];

    [Theory]
    [MemberData(nameof(RolesUnderHeadCoach))]
    public void HeadCoach_permissions_are_superset_of_role(UserRole role)
    {
        var headCoach = _service.PermissionsFor(UserRole.HeadCoach);
        var rolePermissions = _service.PermissionsFor(role);

        headCoach.Should().Contain(rolePermissions,
            $"HeadCoach doit couvrir toutes les permissions de {role}");
    }

    [Fact]
    public void HeadCoach_can_access_all_positions()
    {
        var positions = _service.AllowedPositions(UserRole.HeadCoach);

        positions.Should().BeEquivalentTo(Enum.GetValues<Position>());
    }

    [Fact]
    public void HeadCoach_can_read_medical_but_cannot_edit_diagnosis()
    {
        _service.Can(UserRole.HeadCoach, Permission.ViewMedical).Should().BeTrue();
        _service.Can(UserRole.HeadCoach, Permission.EditMedical).Should().BeFalse();
    }

    [Fact]
    public void HeadCoach_cannot_manage_users_or_scoring_settings()
    {
        _service.Can(UserRole.HeadCoach, Permission.ManageUsers).Should().BeFalse();
        _service.Can(UserRole.HeadCoach, Permission.EditScoringSettings).Should().BeFalse();
    }

    [Fact]
    public void Player_cannot_view_all_players()
    {
        _service.Can(UserRole.Player, Permission.ViewAllPlayers).Should().BeFalse();
        _service.Can(UserRole.Player, Permission.CreateEvaluation).Should().BeFalse();
        _service.AllowedPositions(UserRole.Player).Should().BeEmpty();
    }

    [Fact]
    public void GoalkeeperCoach_cannot_see_attackers()
    {
        var allowed = _service.AllowedPositions(UserRole.GoalkeeperCoach);

        allowed.Should().Contain(Position.Goalkeeper);
        allowed.Should().NotContain(Position.Winger);
        allowed.Should().NotContain(Position.Striker);
        allowed.Should().NotContain(Position.CentralMid);
    }

    [Fact]
    public void Poste_coaches_have_expected_scopes()
    {
        _service.AllowedPositions(UserRole.DefenderCoach)
            .Should().BeEquivalentTo([Position.CentreBack, Position.FullBack]);
        _service.AllowedPositions(UserRole.MidfieldCoach)
            .Should().BeEquivalentTo([Position.DefensiveMid, Position.CentralMid, Position.AttackingMid]);
        _service.AllowedPositions(UserRole.AttackerCoach)
            .Should().BeEquivalentTo([Position.Winger, Position.Striker]);
    }

    [Fact]
    public void Doctor_cannot_view_contract_amounts()
    {
        _service.Can(UserRole.Doctor, Permission.ViewContractsFinance).Should().BeFalse();
        _service.Can(UserRole.Doctor, Permission.ViewMedical).Should().BeTrue();
        _service.Can(UserRole.Doctor, Permission.EditMedical).Should().BeTrue();
    }

    [Fact]
    public void FitnessCoach_cannot_edit_medical_diagnosis()
    {
        _service.Can(UserRole.FitnessCoach, Permission.EditMedical).Should().BeFalse();
        _service.Can(UserRole.FitnessCoach, Permission.ViewMedical).Should().BeTrue();
    }
}
