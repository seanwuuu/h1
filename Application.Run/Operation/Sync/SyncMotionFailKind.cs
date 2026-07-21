namespace Application.Run.Operation.Sync
{
    /// <summary>OperationSyncMotion 失败分类，供 FSM FailChain 区分根因。</summary>
    public enum SyncMotionFailKind
    {
        None,
        ReadyTimeout,
        DriveFault,
        CommandFailed,
        MoveTimeout
    }
}
