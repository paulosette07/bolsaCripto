using System.Text.Json;

using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Email;

namespace BolsaMonitor.Core.Tests;

public sealed class SmtpJsonTests
{
    [Fact]
    public void ParseSettings_LePayloadSemSenhaEMantemCampos()
    {
        const string json = """
            {
              "smtp": {
                "configured": true,
                "enabled": true,
                "host": "smtp.gmail.com",
                "port": 587,
                "secure": false,
                "username": "paulo@gmail.com",
                "fromEmail": "Bolsa Monitor <paulo@gmail.com>",
                "recipientEmail": "destino@gmail.com",
                "hasPassword": true,
                "updatedAt": "2026-12-08T23:00:00Z"
              }
            }
            """;

        var snapshot = SmtpJson.ParseSettings(json);

        Assert.True(snapshot.Configured);
        Assert.True(snapshot.Enabled);
        Assert.Equal("smtp.gmail.com", snapshot.Host);
        Assert.Equal(587, snapshot.Port);
        Assert.False(snapshot.Secure);
        Assert.Equal("paulo@gmail.com", snapshot.Username);
        Assert.Equal("Bolsa Monitor <paulo@gmail.com>", snapshot.FromEmail);
        Assert.Equal("destino@gmail.com", snapshot.RecipientEmail);
        Assert.True(snapshot.HasPassword);
        Assert.NotNull(snapshot.UpdatedAt);
    }

    [Fact]
    public void BuildSaveBody_EnviaCamposNoContratoDaApi()
    {
        var json = SmtpJson.BuildSaveBody(new SmtpSettingsUpdate(
            Enabled: true,
            Host: " smtp.gmail.com ",
            Port: 465,
            Secure: true,
            Username: " user@gmail.com ",
            Password: "app-password",
            FromEmail: " Bolsa <user@gmail.com> ",
            RecipientEmail: " alert@gmail.com "));

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.True(root.GetProperty("enabled").GetBoolean());
        Assert.Equal("smtp.gmail.com", root.GetProperty("host").GetString());
        Assert.Equal(465, root.GetProperty("port").GetInt32());
        Assert.True(root.GetProperty("secure").GetBoolean());
        Assert.Equal("user@gmail.com", root.GetProperty("username").GetString());
        Assert.Equal("app-password", root.GetProperty("password").GetString());
        Assert.Equal("Bolsa <user@gmail.com>", root.GetProperty("fromEmail").GetString());
        Assert.Equal("alert@gmail.com", root.GetProperty("recipientEmail").GetString());
    }

    [Fact]
    public void ParseTestResult_InterpretaSucessoEFalha()
    {
        var ok = SmtpJson.ParseTestResult("""{"ok":true,"to":"a@b.com","message":"E-mail enviado."}""");
        var fail = SmtpJson.ParseTestResult("""{"ok":false,"error":"Autenticação recusada."}""");

        Assert.True(ok.Success);
        Assert.Equal("a@b.com", ok.Recipient);
        Assert.Equal("E-mail enviado.", ok.Message);

        Assert.False(fail.Success);
        Assert.Equal("Autenticação recusada.", fail.Message);
    }
}
