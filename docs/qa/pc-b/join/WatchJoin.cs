#if VORNE_QA && !UNITY_SERVER && !UNITY_EDITOR
using System;
using UnityEngine;
using Vorne.Networking;

namespace Vorne.Runtime
{
    // Observe the existing local QA probe without reading packet contents or supplying input.
    public sealed partial class VorneApp
    {
        internal GameClient JoinObservation => client;
    }

    [DefaultExecutionOrder(1100)]
    internal sealed class WatchJoin : MonoBehaviour
    {
        sealed class Attempt
        {
            public double First = -1, Checking = -1, Map = -1, Waiting = -1, Playing = -1;
            public double LastRx = -1, LastTx = -1, LongestStep, Age;
            public long Tx, Rx;
            public JoinState Last;
            public string Result;
            public float Progress;

            public void Observe(GameClient client, bool finish)
            {
                double now = client.Age;
                if (First < 0) First = now;
                else LongestStep = Math.Max(LongestStep, now - Age);
                Age = now;
                var state = client.Status;
                if (state != JoinState.Failed && state != JoinState.Closed) Last = state;
                switch (state)
                {
                    case JoinState.Checking: if (Checking < 0) Checking = now; break;
                    case JoinState.Map: if (Map < 0) Map = now; break;
                    case JoinState.Waiting: if (Waiting < 0) Waiting = now; break;
                    case JoinState.Playing: if (Playing < 0) Playing = now; break;
                }
                if (Tx != client.BytesSent) { Tx = client.BytesSent; LastTx = now; }
                if (Rx != client.BytesReceived) { Rx = client.BytesReceived; LastRx = now; }
                Progress = client.Progress;
                if (finish)
                {
                    if (state == JoinState.Failed) Result = client.Failure.ToString();
                    else Result = client.Active ? "Joined" : "Incomplete";
                }
            }

            public string Report(int number) => FormattableString.Invariant(
                $"B JOIN index={number} result={Result ?? "Incomplete"} last={Last} age={Age:F5} first={First:F5} checking={Checking:F5} map={Map:F5} waiting={Waiting:F5} playing={Playing:F5} progress={Progress:F7} tx={Tx} rx={Rx} last_tx={LastTx:F5} last_rx={LastRx:F5} max_step={LongestStep:F5}");
        }

        readonly Attempt[] attempts = new Attempt[2];
        VorneApp app;
        GameClient target;
        int count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string scenario = SessionPaths.Argument("probe");
            if (scenario == "move" || scenario == "stay" || scenario == "resume")
                new GameObject("PC B join observation").AddComponent<WatchJoin>();
        }

        void Start()
        {
            app = FindAnyObjectByType<VorneApp>();
            if (!app) throw new InvalidOperationException("VorneApp missing");
            Application.logMessageReceived += OnProbe;
        }

        void Update() => Sample(false);

        void OnProbe(string message, string trace, LogType severity)
        {
            // The probe logs JOIN or STOP before disposing the client in this same Update.
            if (message.StartsWith("VORNE JOIN ", StringComparison.Ordinal) ||
                message.StartsWith("VORNE STOP ", StringComparison.Ordinal))
                Sample(true);
        }

        void Sample(bool finish)
        {
            var client = app.JoinObservation;
            if (client == null) return;
            if (target != client)
            {
                if (count == attempts.Length) throw new InvalidOperationException("Unexpected attempt");
                attempts[count++] = new Attempt();
                target = client;
            }
            var item = attempts[count - 1];
            if (item.Result == null) item.Observe(client, finish);
        }

        void OnApplicationQuit()
        {
            Application.logMessageReceived -= OnProbe;
            for (int i = 0; i < count; ++i) Debug.Log(attempts[i].Report(i + 1));
        }

        void OnDestroy() => Application.logMessageReceived -= OnProbe;
    }
}
#endif
