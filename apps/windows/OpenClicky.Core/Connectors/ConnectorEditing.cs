using OpenClicky.Core.Settings;
using System.Text.Json;
namespace OpenClicky.Core;
public sealed partial class ConnectorRegistry
{
    /// <summary>Reads only the binding selected by this row snapshot; an edit cannot silently rebind a starting job.</summary>
    public ConnectorSecret? Secret(ConnectorInfo expected)
    {
        lock (_sync)
        {
            using var connection = Open();
            return IsCurrent(Read(connection), expected) ? Secret(expected.Key) : null;
        }
    }
    /// <summary>Edits a custom row only. Null binding fields preserve the secret unchanged. Any binding change requires explicit credential discard. Never connects or signs in.</summary>
    public ConnectorInfo EditCustom(ConnectorInfo expected, string displayName, string? label,
        string? endpoint = null, string? command = null, string? arguments = null, bool discardCredentials = false)
    {
        displayName = displayName.Trim();
        if (displayName.Length is 0 or > 60 || displayName.Any(char.IsControl)) throw new ArgumentException("Give the connector a name of up to 60 characters.");
        if (!ConnectorFields.TryValidateLabel(label, out var cleanLabel, out var error)) throw new ArgumentException(error);
        lock (_sync)
        {
            using var connection = Open();
            var current = Read(connection).SingleOrDefault(r => r.Key == expected.Key);
            if (current is null || current != expected) throw new InvalidOperationException("This connector changed. Reopen it before saving.");
            if (current.App is not null && current.App != "composio") throw new InvalidOperationException("Only custom connectors can be edited here.");
            var originalJson = _secrets.Get(SecretName(current.Key)) ?? throw new InvalidOperationException("Configure this connector again.");
            var original = JsonSerializer.Deserialize<ConnectorSecret>(originalJson) ?? throw new InvalidOperationException("Configure this connector again.");
            var next = original;
            var host = current.Host;
            if (current.Kind == ConnectorKind.Remote)
            {
                if (command is not null || arguments is not null) throw new ArgumentException("Remote connectors use an MCP address.");
                if (endpoint is not null) { var uri = ValidateUrl(endpoint); next = next with { Url = uri.AbsoluteUri }; host = uri.Host; }
            }
            else
            {
                if (endpoint is not null) throw new ArgumentException("Local connectors use a command.");
                if (command is not null) { if (!ConnectorFields.TryValidateCommand(command, out var clean, out error)) throw new ArgumentException(error); next = next with { Command = clean }; host = Path.GetFileName(clean); }
                if (arguments is not null) { if (!ConnectorFields.TryParseArguments(arguments, out var args, out error)) throw new ArgumentException(error); next = next with { Arguments = args }; }
            }
            var rebound = original.Url != next.Url || original.Command != next.Command || !(original.Arguments ?? []).SequenceEqual(next.Arguments ?? []);
            if (rebound && !discardCredentials) throw new InvalidOperationException("Changing the address or command requires explicit removal of existing credentials. Reconnect separately afterwards.");
            if (rebound) next = new ConnectorSecret(next.Url, null, null) { Command = next.Command, Arguments = next.Arguments };
            var updated = current with { DisplayName = displayName, Label = cleanLabel, Host = host, Revision = checked(current.Revision + 1), Auth = rebound ? ConnectorAuth.None : current.Auth, SignedIn = rebound ? false : current.SignedIn };
            using var transaction = connection.BeginTransaction();
            using var update = connection.CreateCommand(); update.Transaction = transaction;
            update.CommandText = "UPDATE connectors SET display_name=$name,label=$label,host=$host,revision=$next,auth=$auth,signed_in=$signed WHERE key=$key AND revision=$old AND created_at_utc=$created";
            update.Parameters.AddWithValue("$name", updated.DisplayName); update.Parameters.AddWithValue("$label", (object?)updated.Label ?? DBNull.Value);
            update.Parameters.AddWithValue("$host", host); update.Parameters.AddWithValue("$next", updated.Revision); update.Parameters.AddWithValue("$old", current.Revision);
            update.Parameters.AddWithValue("$key", current.Key); update.Parameters.AddWithValue("$created", current.CreatedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            update.Parameters.AddWithValue("$auth", updated.Auth.ToString().ToLowerInvariant()); update.Parameters.AddWithValue("$signed", updated.SignedIn ? 1 : 0);
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("This connector changed. Reopen it before saving.");
            try { if (rebound) _secrets.Set(SecretName(current.Key), JsonSerializer.Serialize(next)); transaction.Commit(); }
            catch { if (rebound) _secrets.Set(SecretName(current.Key), originalJson); throw; }
            return updated;
        }
    }
}


