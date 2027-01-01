using AmongUs.GameOptions;
using Virial.DI;
using Virial.Events.Player;
using Virial.Game;

namespace Nebula.Player;

[NebulaRPCHolder]
public class PlayerTaskState : AbstractModule<GamePlayer>, PlayerTasks
{
    //Virial.TasksAPIの実装を兼ねています。
    public int CurrentTasks { get; private set; } = 0;
    public int CurrentCompleted { get; private set; } = 0;
    public int TotalTasks { get; private set; } = 0;
    public int TotalCompleted { get; private set; } = 0;
    public int Quota { get; private set; } = 0;
    //パークなどでノルマが減算された量。ノルマが新たに決め直されると0に戻る。
    public int QuotaReductionAmount { get; private set; } = 0;
    public bool IsCrewmateTask { get; private set; } = true;

    AchievementToken<bool>? acTokenGhostTask = null;


    public PlayerTaskState()
    {
        GetTasks(out int shortTasks, out int longTasks, out int commonTasks);
        int sum = shortTasks + longTasks + commonTasks;
        Quota = TotalTasks = CurrentTasks = sum;

        acTokenGhostTask = new("doTaskEvenDead", true, (val, _) => MyContainer.AmOwner && val && Quota >= 8 && TotalCompleted >= Quota);
    }

    public string ToString(bool canSee)
    {
        return canSee ? (TotalCompleted + "/" + Quota) : "?/?";
    }

    //ゲーム終了時の表示用。ノルマが減算されていれば、元のノルマと最終的なノルマを併記する。
    public string ToResultString()
    {
        if (QuotaReductionAmount > 0) return TotalCompleted + "/<size=80%>" + (Quota + QuotaReductionAmount) + "→" + Quota + "</size>";
        return TotalCompleted + "/" + Quota;
    }
    public static void GetTasks(out int shortTasks, out int longTasks, out int commonTasks)
    {
        var option = AmongUsLLImpl.CurrentGameOptionsInstance;
        shortTasks = option.GetInt(Int32OptionNames.NumShortTasks);
        longTasks = option.GetInt(Int32OptionNames.NumLongTasks);
        commonTasks = option.GetInt(Int32OptionNames.NumCommonTasks);
    }

    public void OnCompleteTask()
    {
        RpcUpdateTaskState.Invoke((MyContainer.PlayerId, TaskUpdateMessage.CompleteTask));

        if (acTokenGhostTask != null) acTokenGhostTask.Value &= MyContainer.IsDead;
    }

    //所持タスクやノルマには触れずに、タスクの進捗(TotalCompleted)だけを1つ進めます。ノルマを超えることもあります。
    public void GainTotalCompleted()
    {
        RpcUpdateTaskState.Invoke((MyContainer.PlayerId, TaskUpdateMessage.GainTotalCompleted));
    }

    public void BecomeToOutsider()
    {
        RpcUpdateTaskState.Invoke((MyContainer.PlayerId, TaskUpdateMessage.BecomeToOutsider));
    }

    public void BecomeToCrewmate()
    {
        RpcUpdateTaskState.Invoke((MyContainer.PlayerId, TaskUpdateMessage.BecomeToCrewmate));
    }

    public void WaiveAndBecomeToCrewmate()
    {
        Quota = 0;
        QuotaReductionAmount = 0;
        IsCrewmateTask = true;
        RpcSyncTaskState.Invoke(this);
    }

    public void WaiveAllTasksAsOutsider()
    {
        IsCrewmateTask = false;
        ReplaceTasks(0);
    }

    //指定の個数だけタスクを免除します。
    public void ExemptTasks(int tasks)
    {
        CurrentTasks -= tasks;
        TotalTasks -= tasks;
        Quota -= tasks;
        RpcSyncTaskState.Invoke(this);
    }

    //いま保持しているタスクを新たなものに切り替えます。
    public void ReplaceTasks(int tasks, int unacquired = 0)
    {
        CurrentTasks = tasks;
        CurrentCompleted = 0;
        TotalTasks = tasks;
        TotalCompleted = 0;
        Quota = tasks + unacquired;
        QuotaReductionAmount = 0;
        RpcSyncTaskState.Invoke(this);
    }

    //タスクノルマを削減します。
    public void QuotaReduction(int reduction)
    {
        int actual = Math.Clamp(reduction, 0, Quota);
        Quota -= actual;
        QuotaReductionAmount += actual;
        RpcSyncTaskState.Invoke(this);
    }

    public void GainExtraTasks(int tasks, bool addQuota = false, int unacquired = 0, bool sync = true)
    {
        TotalTasks += tasks;
        CurrentTasks = tasks;
        CurrentCompleted = 0;
        if (addQuota) Quota += tasks;
        if (unacquired > 0) Quota += unacquired;
        if(sync) RpcSyncTaskState.Invoke(this);
    }

    public void RpcSync()
    {
        RpcSyncTaskState.Invoke(this);
    }
    public void ReleaseAllTaskState()
    {
        TotalCompleted = 0;
        TotalTasks = 0;
        CurrentCompleted = 0;
        CurrentTasks = 0;
        Quota = 0;
        QuotaReductionAmount = 0;
        RpcSyncTaskState.Invoke(this);
        RecomputeTasks(0, 0, 0);
    }

    private void RemoveAllTasks()
    {
        MyContainer.VanillaPlayer.myTasks.RemoveAll((Il2CppSystem.Predicate<PlayerTask>)((task) => {
            if (AmongUsLLImpl.ShipStatusInstance.SpecialTasks.Any(t => t.TaskType == task.TaskType)) return false;
            GameObject.Destroy(task.gameObject);
            return true;
        }));
    }

    public void ResetTasksLocal(List<NetworkedPlayerInfo.TaskInfo> tasks)
    {
        RemoveAllTasks();

        foreach(var t in tasks.Select(task =>
        {
            var orig = AmongUsLLImpl.ShipStatusInstance.GetTaskById(task.TypeId);
            var t = GameObject.Instantiate<NormalPlayerTask>(orig, AmongUsLLImpl.LocalPlayer.transform);
            t.Id = task.Id;
            t.Index = t.Index;
            t.Owner = AmongUsLLImpl.LocalPlayer;
            t.Initialize();
            GameOperatorManager.Instance?.Run(new PlayerGetTaskLocalEvent(MyContainer, t));
            return t;
        })) MyContainer.VanillaPlayer.myTasks.Add(t);
    }

    private void RecomputeTasks(int shortTasks, int longTasks, int commonTasks)
    {
        RemoveAllTasks();

        Il2CppSystem.Collections.Generic.List<byte> newTaskIdList = new();
        Il2CppSystem.Collections.Generic.List<NormalPlayerTask> taskCandidates = new();
        Il2CppSystem.Collections.Generic.HashSet<TaskTypes> hashSet = new();
        int num = 0;

        var ship = AmongUsLLImpl.ShipStatusInstance;

        num = 0; foreach (var t in ship.CommonTasks.ToList().OrderBy(t => Guid.NewGuid())) taskCandidates.Add(t);
        ship.AddTasksFromList(ref num, commonTasks, newTaskIdList, hashSet, taskCandidates);
        
        taskCandidates.Clear();

        num = 0; foreach (var t in ship.LongTasks.ToList().OrderBy(t => Guid.NewGuid())) taskCandidates.Add(t);
        ship.AddTasksFromList(ref num, longTasks, newTaskIdList, hashSet, taskCandidates);

        taskCandidates.Clear();

        num = 0; foreach (var t in ship.ShortTasks.ToList().OrderBy(t => Guid.NewGuid())) taskCandidates.Add(t);
        ship.AddTasksFromList(ref num, shortTasks, newTaskIdList, hashSet, taskCandidates);

        var data = MyContainer.VanillaPlayer.Data;
        data.Tasks = new(newTaskIdList.Count);
        for (int i = 0; i < newTaskIdList.Count; i++)
        {
            data.Tasks.Add(new NetworkedPlayerInfo.TaskInfo(newTaskIdList[i], (uint)i));
            data.Tasks[i].Id = (uint)i;
        }

        for (int i = 0; i < data.Tasks.Count; i++)
        {
            NetworkedPlayerInfo.TaskInfo taskInfo = data.Tasks[i];
            NormalPlayerTask normalPlayerTask = GameObject.Instantiate<NormalPlayerTask>(ship.GetTaskById(taskInfo.TypeId), MyContainer.VanillaPlayer.transform);
            normalPlayerTask.Id = taskInfo.Id;
            normalPlayerTask.Owner = MyContainer.VanillaPlayer;
            normalPlayerTask.Initialize();
            GameOperatorManager.Instance?.Run(new PlayerGetTaskLocalEvent(MyContainer, normalPlayerTask));
            MyContainer.VanillaPlayer.myTasks.Add(normalPlayerTask);
        }
    }

    public void ReplaceTasksAndRecompute(int numOfTasks, bool containsCommonTasks)
    {
        if (numOfTasks <= 2) ReplaceTasksAndRecompute(numOfTasks, 0, 0);
        else
        {
            int commonTasks = 0;
            int shortTasks = 0;
            int longTasks = 0;
            for (int i = 0; i < numOfTasks; i++)
            {
                if (containsCommonTasks && Mathn.Prob(0.2f) && commonTasks < 2)
                    commonTasks++;
                else if (Mathn.Prob(0.3f))
                    longTasks++;
                else
                    shortTasks++;
            }
            ReplaceTasksAndRecompute(shortTasks, longTasks, commonTasks);
        }
    }

    public void Custom(int completed, int quota, bool asCrewmateTask)
    {
        RemoveAllTasks();
        SetProgress(completed, quota, asCrewmateTask);
    }

    //所持しているタスクはそのままに、進捗とノルマだけを設定します。
    public void SetProgress(int completed, int quota, bool asCrewmateTask)
    {
        TotalCompleted = completed;
        CurrentCompleted = completed;
        TotalTasks = quota;
        CurrentTasks = quota;
        Quota = quota;
        QuotaReductionAmount = 0;
        IsCrewmateTask = asCrewmateTask;
        RpcSync();
    }

    //実際に保持しているタスクも再計算します
    public void ReplaceTasksAndRecompute(int shortTasks,int longTasks,int commonTasks) {
        RecomputeTasks(shortTasks, longTasks, commonTasks);
        ReplaceTasks(shortTasks + longTasks + commonTasks);
    }

    //実際に保持しているタスクも再計算します
    public void GainExtraTasksAndRecompute(int shortTasks, int longTasks, int commonTasks,bool addQuota = false) {
        RecomputeTasks(shortTasks,longTasks,commonTasks);
        GainExtraTasks(shortTasks+longTasks+commonTasks,addQuota);
    }

    private void RewindTasks(int numOfTasks)
    {
        numOfTasks = Mathn.Min(CurrentCompleted, numOfTasks);
        CurrentCompleted -= numOfTasks;
        TotalCompleted -= numOfTasks;

        ShipStatus ship = AmongUsLLImpl.ShipStatusInstance;

        var data = MyContainer.VanillaPlayer.Data;
        var transform = MyContainer.VanillaPlayer.transform;

        List<int> indexCand = [];
        for (int i = 0; i < data.Tasks.Count; i++)
        {
            NetworkedPlayerInfo.TaskInfo taskInfo = data.Tasks[i];
            if (!taskInfo.Complete) continue;
            NormalPlayerTask normalPlayerTask = ship.GetTaskById(taskInfo.TypeId);
            if (normalPlayerTask) indexCand.Add(i);
        }

        var mytasks = MyContainer.VanillaPlayer.myTasks;

        for (int i = 0; i < numOfTasks; i++)
        {
            var selectedIndex = indexCand.Random();
            indexCand.Remove(selectedIndex);

            NetworkedPlayerInfo.TaskInfo taskInfo = data.Tasks[selectedIndex];
            taskInfo.Complete = false;
            NormalPlayerTask normalPlayerTask = GameObject.Instantiate<NormalPlayerTask>(ship.GetTaskById(taskInfo.TypeId), transform);
            normalPlayerTask.Id = taskInfo.Id;
            normalPlayerTask.Owner = MyContainer.VanillaPlayer;
            normalPlayerTask.Initialize();
            int index = mytasks.FindIndex((Il2CppSystem.Predicate<PlayerTask>)(task => task.Id == taskInfo.Id));
            var oldTask = mytasks[index];
            GameObject.Destroy(oldTask.gameObject);
            mytasks[index] = normalPlayerTask;
        }

        RpcSyncTaskState.Invoke(this);
    }

    private static RemoteProcess<PlayerTaskState> RpcSyncTaskState = new RemoteProcess<PlayerTaskState>(
        "SyncTaskState",
        (writer, message) =>
        {
            writer.Write(message.MyContainer.PlayerId);
            writer.Write(message.CurrentTasks);
            writer.Write(message.CurrentCompleted);
            writer.Write(message.TotalTasks);
            writer.Write(message.TotalCompleted);
            writer.Write(message.Quota);
            writer.Write(message.QuotaReductionAmount);
            writer.Write(message.IsCrewmateTask);
        },
        (reader) =>
        {
            var task = NebulaGameManager.Instance?.GetPlayer(reader.ReadByte())?.Tasks.Unbox();
            if (task != null)
            {
                task.CurrentTasks = reader.ReadInt32();
                task.CurrentCompleted = reader.ReadInt32();
                task.TotalTasks = reader.ReadInt32();
                task.TotalCompleted = reader.ReadInt32();
                task.Quota = reader.ReadInt32();
                task.QuotaReductionAmount = reader.ReadInt32();
                task.IsCrewmateTask = reader.ReadBoolean();
            }
            return task!;
        },
        (message, isCalledByMe) => { if (message != null) OnTaskUpdated(message.MyContainer); }
        );

    private enum TaskUpdateMessage
    {
        CompleteTask,
        BecomeToCrewmate,
        BecomeToOutsider,
        WaiveTasks,
        GainTotalCompleted
    }

    private static RemoteProcess<(byte playerId, TaskUpdateMessage type)> RpcUpdateTaskState = new(
        "UpdateTaskState",
        (message, isCalledByMe) => {
            var player = GamePlayer.GetPlayer(message.playerId);
            if (player == null) return;
            var task = player!.Tasks.Unbox();
            if (task != null)
            {
                switch (message.type)
                {
                    case TaskUpdateMessage.CompleteTask:
                        task.CurrentCompleted++;
                        task.TotalCompleted++;
                        GameOperatorManager.Instance?.Run(new PlayerTaskCompleteEvent(player, false));
                        break;
                    case TaskUpdateMessage.BecomeToCrewmate:
                        task.IsCrewmateTask = true;
                        break;
                    case TaskUpdateMessage.BecomeToOutsider:
                        task.IsCrewmateTask = false;
                        break;
                    case TaskUpdateMessage.WaiveTasks:
                        task.Quota = 0;
                        task.QuotaReductionAmount = 0;
                        break;
                    case TaskUpdateMessage.GainTotalCompleted:
                        task.TotalCompleted++;
                        GameOperatorManager.Instance?.Run(new PlayerTaskCompleteEvent(player, true));
                        break;
                }
            }
            OnTaskUpdated(player);
        }
        );

    private static void OnTaskUpdated(GamePlayer player)
    {
        GameOperatorManager.Instance?.Run(new PlayerTaskUpdateEvent(player));
    }

    bool PlayerTasks.ExemptTasks(int numOfTasks)
    {
        if (!MyContainer.AmOwner) return false;
        if (Quota < numOfTasks) return false;
        ExemptTasks(numOfTasks);
        return true;
    }

    bool PlayerTasks.ReplaceTasks(int commonTasks, int shortTasks, int longTasks)
    {
        if (!MyContainer.AmOwner) return false;
        ReplaceTasksAndRecompute(shortTasks, longTasks, commonTasks);
        return true;
    }

    bool PlayerTasks.GainExtraTasks(int commonTasks, int shortTasks, int longTasks, bool addQuota)
    {
        if (!MyContainer.AmOwner) return false;
        GainExtraTasksAndRecompute(shortTasks, longTasks, commonTasks, addQuota);
        return true;
    }

    bool PlayerTasks.RewindTasks(int numOfTasks)
    {
        if (!MyContainer.AmOwner) return false;
        if (CurrentCompleted < numOfTasks) return false;
        RewindTasks(numOfTasks);
        return true;
    }
}