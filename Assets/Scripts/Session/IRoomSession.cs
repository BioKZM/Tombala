using System;
using Tombala.Rules;

namespace Tombala.Session
{
    /// <summary>
    /// Ekranların oyunla konuştuğu tek kapı. Odayı kuranda HostRoom, katılanda ClientRoom çalışır; ekran farkı bilmez.
    /// </summary>
    public interface IRoomSession
    {
        event Action<RoomState> RoomChanged;
        event Action<MatchSnapshot> SnapshotReceived;
        event Action<MatchEvent> EventReceived;

        /// <summary>Oda kapandı ya da bağlantı koptu. Değer: oyuncuya gösterilecek sebep.</summary>
        event Action<string> Closed;

        bool IsHost { get; }
        RoomState Room { get; }

        void Tick(float deltaSeconds);
        void Send(PlayerCommand command);
        void SetReady(bool isReady);
        void Leave();
    }
}
