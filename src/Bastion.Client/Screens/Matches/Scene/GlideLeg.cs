using Microsoft.Xna.Framework;

namespace Bastion.Client.Screens.Matches.Scene;

internal readonly record struct GlideLeg(Vector3 Origin, Vector3 Destination, long StartTimestamp);
