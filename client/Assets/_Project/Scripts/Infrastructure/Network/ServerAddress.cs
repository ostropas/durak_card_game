using System;
using UnityEngine;

namespace Durak.Client.Infrastructure.Network
{
    internal static class ServerAddress
    {
        private const string Local = "ws://localhost:5211/ws";
        private const string Cloud = "wss://durak-server-kjvzmsdxsq-ew.a.run.app/ws";

        public static Uri Realtime => new(Debug.isDebugBuild ? Local : Cloud);
    }
}
