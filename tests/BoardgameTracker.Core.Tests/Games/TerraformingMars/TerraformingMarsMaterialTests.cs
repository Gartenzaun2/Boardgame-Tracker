using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Core.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsMaterialTests {
    [Fact(DisplayName = "Canonical GUIDs compare and hash by material type independently of edits")]
    public void KeepsTypedIdentity() {
        Guid id = Guid.NewGuid();
        TerraformingMarsPlan plan = TerraformingMarsPlan.CreateUserDefined(" My plan ", id: id);
        TerraformingMarsPlan samePlan = TerraformingMarsPlan.CreateUserDefined("Other", id: id);
        TerraformingMarsCorporation corporation = TerraformingMarsCorporation.CreateUserDefined(" Corp ", id: id);
        TerraformingMarsPlanId alternate = new(id.ToString("N").ToUpperInvariant());

        Assert.Equal(id.ToString("D"), alternate.Value);
        Assert.Equal(plan.Id, alternate);
        Assert.Equal(plan.Id.GetHashCode(), alternate.GetHashCode());
        Assert.NotEqual<object>(plan.Id, corporation.Id);
        Assert.NotEqual<object>(plan, corporation);
        Assert.Equal("My plan", plan.UserName);
        Assert.Equal("Corp", corporation.UserName);
        plan.Edit("Renamed", true);
        corporation.Edit(" Updated ", true);
        Assert.Equal(samePlan, plan);
        Assert.Equal(samePlan.GetHashCode(), plan.GetHashCode());
        Assert.Equal(new TerraformingMarsCorporationId(id.ToString("B")), corporation.Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => plan.Edit(new string('a', 121), false));
        Assert.Throws<ArgumentException>(() => corporation.Edit(" ", false));
        Assert.Equal("Renamed", plan.UserName);
        Assert.True(plan.IsArchived);
        Assert.Equal("Updated", corporation.UserName);
        Assert.True(corporation.IsArchived);
    }

    [Theory(DisplayName = "Both ID types reject malformed catalog keys")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Hellas")]
    [InlineData("bad--key")]
    [InlineData("two words")]
    public void RejectInvalidId(string key) {
        Assert.Throws<ArgumentException>(() => new TerraformingMarsPlanId(key));
        Assert.Throws<ArgumentException>(() => new TerraformingMarsCorporationId(key));
    }

    [Fact(DisplayName = "User GUIDs cannot masquerade as official entries and official names cannot be edited")]
    public void ProtectCatalog() {
        TerraformingMarsPlan plan = TerraformingMarsPlan.CreateBuiltIn(new("terra-cimmeria"));
        TerraformingMarsCorporation corporation = TerraformingMarsCorporation.CreateBuiltIn(new("ecoline"));
        Assert.Throws<InvalidOperationException>(() => plan.Edit("New", true));
        Assert.Throws<InvalidOperationException>(() => corporation.Edit("New", true));
        Assert.Null(plan.UserName);
        Assert.Null(corporation.UserName);
        Assert.False(plan.IsArchived);
        Assert.False(corporation.IsArchived);

        string key = Guid.NewGuid().ToString();
        Assert.Throws<ArgumentException>(() => TerraformingMarsPlan.CreateBuiltIn(new(key)));
        Assert.Throws<ArgumentException>(() => TerraformingMarsCorporation.CreateBuiltIn(new(key)));
        Assert.Throws<ArgumentOutOfRangeException>(() => TerraformingMarsPlan.CreateUserDefined("Plan", id: Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => TerraformingMarsCorporation.CreateUserDefined("Corp", id: Guid.Empty));
    }

    [Fact(DisplayName = "Default structs cannot become keys or substitute for absent historical references")]
    public void RejectUninitializedIdentity() {
        Assert.Throws<InvalidOperationException>(() => default(TerraformingMarsPlanId).Value);
        Assert.Throws<InvalidOperationException>(() => default(TerraformingMarsCorporationId).Value);
        Assert.Throws<ArgumentException>(() => TerraformingMarsPlan.CreateBuiltIn(default));
        Assert.Throws<ArgumentException>(() => TerraformingMarsCorporation.CreateBuiltIn(default));
        Assert.Throws<ArgumentException>(() => TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), default(TerraformingMarsPlanId), null, null, null));
        Assert.Throws<ArgumentException>(() => TerraformingMarsGameSessionPlayer.CreateHistorical(new(Guid.NewGuid(), Guid.NewGuid(), null), default(TerraformingMarsCorporationId)));

        // Invoke the private materialization constructor before EF supplies the key.
        TerraformingMarsPlan first = (TerraformingMarsPlan)Activator.CreateInstance(typeof(TerraformingMarsPlan), nonPublic: true)!;
        TerraformingMarsPlan second = (TerraformingMarsPlan)Activator.CreateInstance(typeof(TerraformingMarsPlan), nonPublic: true)!;
        Assert.NotEqual(first, second);
    }
}
