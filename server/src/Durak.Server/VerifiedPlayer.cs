using Durak.Domain;

namespace Durak.Server;

internal sealed record VerifiedPlayer(PlayerId Id, string FirebaseUid);
