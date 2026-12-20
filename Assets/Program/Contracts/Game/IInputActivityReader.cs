using R3;

namespace Hackathon26Win07.Contracts.Game
{
    // 入力の様子を読むだけの契約（W87、操作の案内）。実装は Type I。
    // 営業を進める入力は IInputSessionWriter・IInputSessionReader が受け渡す。ここの値で営業の状態を変えない。
    // 停止中や開店前も実際の操作をそのまま出すので、数えるかどうかは読む側が決める。
    public interface IInputActivityReader
    {
        // 鍋・火を動かすキーなどを押し続けている間 true
        ReadOnlyReactiveProperty<bool> PotMoving { get; }
        ReadOnlyReactiveProperty<bool> FireMoving { get; }

        // 有効なつまみの位置がある間 true（ホイールではなく、つまみが効く）。
        // つないだだけで、位置がまだ届いていない間は false
        ReadOnlyReactiveProperty<bool> KnobConnected { get; }

        // 火力を操作するたびに流れる。つまみの最初の位置・抜き差し・細かい揺れは含まない
        Observable<Unit> PowerOperated { get; }
    }
}
