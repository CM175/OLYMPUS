/// <summary>Distributes a fixed HP budget across frames without paying for overshoot.</summary>
public struct HealthEffectSchedule
{
    private readonly int _total;
    private readonly double _duration;
    private double _elapsed;
    private int _issued;

    public HealthEffectSchedule(int total, double duration)
    {
        _total = total;
        _duration = duration;
        _elapsed = 0;
        _issued = 0;
    }

    public bool Complete => _issued >= _total;

    public int Advance(double deltaTime)
    {
        if (Complete || !(deltaTime > 0)) return 0;
        _elapsed += deltaTime;
        int due = _elapsed >= _duration ? _total : (int)(_total * _elapsed / _duration);
        int amount = due - _issued;
        _issued = due;
        return amount;
    }
}
