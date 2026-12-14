using Il2CppInterop.Generator.Extensions;
using InnerNet;
using Nebula.Modules.Logging;
using Nebula.Online;
using Nebula.Scripts;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine.IO;
using Virial;
using Virial.Assignable;
using Virial.Game;
using Virial.Runtime;
using Virial.Text;

namespace Nebula.Modules;


[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public class NebulaRPCHolder : Attribute
{

}


public class NebulaRPCInvoker
{

    Action<MessageWriter> sender;
    Action localBodyProcess;
    int hash;
    public bool IsDummy { get; private set; }
    
    public NebulaRPCInvoker(int hash, Action<MessageWriter> sender, Action localBodyProcess)
    {
        this.hash = hash;
        this.sender = sender;
        this.localBodyProcess = localBodyProcess;
        this.IsDummy = false;
    }

    public NebulaRPCInvoker(Action localAction)
    {
        this.hash = 0;
        this.sender = null!;
        this.localBodyProcess = localAction;
        this.IsDummy = true;
    }

    public void Invoke(MessageWriter writer)
    {
        writer.Write(hash);
        sender.Invoke(writer);
        InvokeLocalSafely();
    }

    internal void InvokeLocalSafely()
    {
        try
        {
            localBodyProcess.Invoke();
        }
        catch (Exception ex)
        {
            string name = IsDummy ? "Dummy" : (RemoteProcessBase.AllNebulaProcess.TryGetValue(hash, out var rpc) ? rpc.Name : hash.ToString());
            NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC (Invoke: {name})\n" + ex.ToString());
        }
    }

    /// <summary>
    /// RPCプロセスやダミーのRPCプロセスを送信します。
    /// 送信のタイミングはRouterの都合に準じます。
    /// </summary>
    public void InvokeSingle()
    {
        if (IsDummy)
            RPCRouter.SendDummy(localBodyProcess);
        else
            RPCRouter.SendRpc("Invoker", hash, (writer) => sender.Invoke(writer), () => localBodyProcess.Invoke(), true);
    }

    /// <summary>
    /// Routerの都合を無視して、プロセスをローカルでのみ実行します。
    /// </summary>
    public void InvokeLocal()
    {
        localBodyProcess.Invoke();
    }
}

public static class RPCRouter
{
    public class RPCSection : IDisposable
    {
        public string Name;
        private WinCheckBlocker.WinCheckSection? checkWinningBlocker = null;
        public void Dispose()
        {
            if (currentSection != this) return;

            currentSection = null;
            //NebulaPlugin.Log.Print(NebulaLog.LogLevel.Log, $"End Evacuating Rpcs ({Name}, Size = {evacuateds.Count})");

            try
            {
                var rpcArray = evacuateds.ToArray();
                evacuateds.Clear();
                CombinedRemoteProcess.CombinedRPC.Invoke(checkWinningBlocker != null, rpcArray);
            }
            catch (Exception ex)
            {
                NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC section ({Name})\n" + ex.ToString());
            }
            finally
            {
                //例外が起きても勝利判定のブロックは必ず解除する
                checkWinningBlocker?.Dispose();
                checkWinningBlocker = null;
            }
        }

        public RPCSection(string? name = null, bool blockCheckWinning = false)
        {
            Name = name ?? "Untitled";
            if (currentSection == null)
            {
                currentSection = this;
                //NebulaPlugin.Log.Print(NebulaLog.LogLevel.Log,  $"Start Evacuating Rpcs ({Name})");
            }else {
                //NebulaPlugin.Log.Print(NebulaLog.LogLevel.Log, $"Rpc section \"{Name}\" is in \"{currentSection.Name}\"! It is ignored.");
            }

            if (blockCheckWinning && currentSection.checkWinningBlocker == null) currentSection.checkWinningBlocker = WinCheckBlocker.CreateSection(name);
        }
    }

    static public RPCSection CreateSection(string? label = null, bool blockCheckWinning = false) => new RPCSection(label, blockCheckWinning);

    static RPCSection? currentSection = null;
    static List<NebulaRPCInvoker> evacuateds = new();

    public static void SendDummy(Action localProcess)
    {
        if (currentSection == null) localProcess.Invoke();
        else
        {
            evacuateds.Add(new(localProcess));
        }
    }

    public static void SendRpc(string name, int hash, Action<MessageWriter> sender, Action localBodyProcess, bool shouldBeReliable) {
        if(currentSection == null)
        {
            var origWriter = AmongUsLLImpl.AmongUsClientInstance.StartRpcImmediately(AmongUsLLImpl.LocalPlayer.NetId, 128, shouldBeReliable ? Hazel.SendOption.Reliable : Hazel.SendOption.None, -1);
            var virialWriter = MessageWriter.Get();
            virialWriter.Write(hash);
            sender.Invoke(virialWriter);
            virialWriter.End(origWriter);
            AmongUsLLImpl.AmongUsClientInstance.FinishRpcImmediately(origWriter);

            try
            {
                localBodyProcess.Invoke();
            }
            catch(Exception ex)
            {
                NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC (Invoke: {name})\n" + ex.ToString());
            }

            //NebulaPlugin.Log.PrintWithBepInEx(NebulaLog.LogLevel.Log, null, $"Called RPC : {name}");
        }
        else
        {
            evacuateds.Add(new(hash, sender, localBodyProcess));

            //NebulaPlugin.Log.Print(NebulaLog.LogLevel.Log, $"Evacuated RPC : {name} (by {currentSection!.Name})");
        }
    }
}

[NebulaPreprocess(PreprocessPhase.FixStructure)]
public class RemoteProcessBase
{
    static public Dictionary<int, RemoteProcessBase> AllNebulaProcess = new();


    public int Hash { get; private set; } = -1;
    public string Name { get; private set; }
    public bool ShouldBeReliable { get; private init; } = true;

    public RemoteProcessBase(string name, bool shouldBeReliable)
    {
        Hash = name.ComputeConstantHash();
        Name = name;

        if (AllNebulaProcess.ContainsKey(Hash)) NebulaLogger.Instance.Error(name + " is duplicated. (" + Hash + ")");
        else NebulaLogger.Instance.Message(name + " is registered. (" + Hash + ")");

        AllNebulaProcess[Hash] = this;
        ShouldBeReliable = shouldBeReliable;
    }

    static Dictionary<string, RemoteProcess<object[]>> harmonyRpcMap = new();
    static private void WrapRpcMethod(Harmony harmony, MethodInfo method)
    {
        //元の静的メソッドをコピーしておく
        var copiedOriginal = harmony.Patch(method);

        //メソッド呼び出しのパラメータを取得
        var parameters = method.GetParameters();

        //RPCを定義し、登録

        List<(Action<MessageWriter, object> writer, Func<MessageReader, object> reader)> processList = new();
        if (!method.IsStatic) processList.Add(RemoteProcessAsset.GetProcess(method.DeclaringType!));
        processList.AddRange(parameters.Select(p => RemoteProcessAsset.GetProcess(p.ParameterType)));
        
        RemoteProcess<object[]> rpc = new(method.DeclaringType!.FullName + "." + method.Name,
            (writer, args) =>
            {
                for (int i = 0; i < processList.Count; i++) processList[i].writer(writer, args[i]);
            },
            (reader) =>
            {
                return processList.Select(p => p.reader(reader)).ToArray();
            },
            (args, _) =>
            {
                copiedOriginal.Invoke(null, args);
            }
            );
        harmonyRpcMap[method.DeclaringType!.FullName + "." + method.Name] = rpc;

        //静的メソッドをRPC呼び出しに変更
        static bool RpcPrefix(object? __instance, object[] __args, MethodBase __originalMethod)
        {
            var name = __originalMethod.DeclaringType!.FullName + "." + __originalMethod.Name;
            if (!__originalMethod.IsStatic) __args = __args.Prepend(__instance!).ToArray();
            harmonyRpcMap[name].Invoke(__args);
            return false;
        }
        
        var prefixInfo = RpcPrefix;
        
        var newMethod = harmony.Patch(method, new HarmonyMethod(prefixInfo.Method));
    }

    static IEnumerator Preprocess(NebulaPreprocessor preprocessor)
    {
        yield return preprocessor.SetLoadingText("Building Remote Procedure Calls");

        var types = Assembly.GetAssembly(typeof(RemoteProcessBase))?.GetTypes().Where((type) => type.IsDefined(typeof(NebulaRPCHolder)));
        if (types == null) yield break;

        foreach (var type in types)
        {
            Helpers.RunStaticConstructor(type);
            foreach(var method in type.GetMethods().Where(m => m.IsDefined(typeof(NebulaRPC)))) WrapRpcMethod(NebulaPlugin.Harmony, method);
        }

        //全アドオンに対してRPCをセットアップ
        foreach (var script in AddonScriptManager.ScriptAssemblies)
        {
            foreach (var t in script.Assembly.GetTypes())
            {
                Helpers.RunStaticConstructor(t);
                foreach (var method in t.GetMethods().Where(m => m.IsDefined(typeof(NebulaRPC))))
                {
                    //RPCを持つならハンドシェイクが必要
                    script.Addon.MarkAsNeedingHandshake();
                    WrapRpcMethod(NebulaPlugin.Harmony, method);
                }
            }
        }
    }

    public virtual void Receive(MessageReader reader) { }
}

public abstract class RemoteProcessArgumentBase
{
    internal abstract object ReadDynamic(MessageReader reader);
    internal abstract void WriteDynamic(MessageWriter writer, object obj);

    private static Dictionary<Type, RemoteProcessArgumentBase> dynamicProcessDic = [];
    internal static RemoteProcessArgumentBase? Get(Type type) {
        if (!dynamicProcessDic.ContainsKey(type)) Helpers.RunStaticConstructor(type);
        return dynamicProcessDic.TryGetValue(type, out var val) ? val : null;
    }
    protected void Register(Type type, RemoteProcessArgumentBase process) => dynamicProcessDic[type] = process;

    static RemoteProcessArgumentBase()
    {
        new RemoteProcessArgument<byte>((writer, val) => writer.Write(val), reader => reader.ReadByte());

        new RemoteProcessArgument<short>((writer, val) => writer.Write(val), reader => reader.ReadInt16());
        new RemoteProcessArgument<ushort>((writer, val) => writer.Write(val), reader => reader.ReadUInt16());
        new RemoteProcessArgument<int>((writer, val) => writer.Write(val), reader => reader.ReadInt32());
        new RemoteProcessArgument<uint>((writer, val) => writer.Write(val), reader => reader.ReadUInt32());
        new RemoteProcessArgument<ulong>((writer, val) => writer.Write(val), reader => reader.ReadUInt64());

        new RemoteProcessArgument<float>((writer, val) => writer.Write(val), reader => reader.ReadSingle());
        new RemoteProcessArgument<bool>((writer, val) => writer.Write(val), reader => reader.ReadBoolean());
        new RemoteProcessArgument<string>((writer, val) => writer.Write(val), reader => reader.ReadString());

        new RemoteProcessArgument<Vector2>((writer, vec) =>
        {
            writer.Write(vec.x);
            writer.Write(vec.y);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle()));
        new RemoteProcessArgument<Vector3>((writer, vec) =>
        {
            writer.Write(vec.x);
            writer.Write(vec.y);
            writer.Write(vec.z);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        new RemoteProcessArgument<Vector4>((writer, vec) =>
        {
            writer.Write(vec.x);
            writer.Write(vec.y);
            writer.Write(vec.z);
            writer.Write(vec.w);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));

        new RemoteProcessArgument<VVector2>((writer, vec) =>
        {
            writer.Write(vec.x);
            writer.Write(vec.y);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle()));
        new RemoteProcessArgument<VVector3>((writer, vec) =>
        {
            writer.Write(vec.x);
            writer.Write(vec.y);
            writer.Write(vec.z);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        new RemoteProcessArgument<VVector4>((writer, vec) =>
        {
            writer.Write(vec.x);
            writer.Write(vec.y);
            writer.Write(vec.z);
            writer.Write(vec.w);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
        new RemoteProcessArgument<VColor>((writer, vec) =>
        {
            writer.Write(vec.R);
            writer.Write(vec.G);
            writer.Write(vec.B);
            writer.Write(vec.A);
        }, reader => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));

        new RemoteProcessArgument<OutfitCandidate>((writer, outfit) =>
        {
            writer.Write(outfit.Outfit.Id.ownerId);
            writer.Write(outfit.Outfit.Id.outfitId);
            writer.Write(outfit.Tag);
            writer.Write(outfit.Priority);
            writer.Write(outfit.SelfAware);
            writer.Write(outfit.IgnoreMask?.AsRawPattern ?? 0u);
        }, reader => {
            OutfitDefinition? outfit = null;
            NebulaGameManager.Instance?.TryGetOutfit(new(reader.ReadInt32(), reader.ReadInt32()), out outfit);
            return new OutfitCandidate(outfit!, reader.ReadString(), reader.ReadInt32(), reader.ReadBoolean(), BitMasks.AsPlayer(reader.ReadUInt32()));
        });

        new RemoteProcessArgument<TimeLimitedModulator>((writer, mod) =>
        {
            writer.Write(mod.Timer);
            writer.Write(mod.CanPassMeeting);
            writer.Write(mod.Priority);
            writer.Write(mod.DuplicateTag);

            if (mod is SpeedModulator sm)
            {
                writer.Write(1);
                writer.Write(sm.Num);
                writer.Write(sm.DirectionalNum.x);
                writer.Write(sm.DirectionalNum.y);
                writer.Write(sm.DirectionalNum.z);
                writer.Write(sm.DirectionalNum.w);
                writer.Write(sm.IsMultiplier);
                writer.Write(sm.CanBeAware);
            }
            else if (mod is SizeModulator sim)
            {
                writer.Write(2);
                writer.Write(sim.Size.x);
                writer.Write(sim.Size.y);
                writer.Write(sim.CanBeAware);
                writer.Write(sim.Smooth);
            }
            else if (mod is ColorModulator cm)
            {
                writer.Write(5);
                writer.Write(cm.R);
                writer.Write(cm.G);
                writer.Write(cm.B);
                writer.Write(cm.CanBeAware);
                writer.Write(cm.Smooth);
            }
            else if (mod is FloatModulator fm)
            {
                writer.Write(4);
                writer.Write(fm.Attribute.Id);
                writer.Write(fm.Num);
                writer.Write(fm.CanBeAware);
            }
            else if (mod is AttributeModulator am)
            {
                writer.Write(3);
                writer.Write(am.Attribute.Id);
                writer.Write(am.CanBeAware);
            }
        }, reader => {
            float timer = reader.ReadSingle();
            bool canPassMeeting = reader.ReadBoolean();
            int priority = reader.ReadInt32();
            string dupTag = reader.ReadString();
            int type = reader.ReadInt32();

            if (type == 1)
                return new SpeedModulator(reader.ReadSingle(), new VVector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), reader.ReadBoolean(), timer, canPassMeeting, priority, dupTag, reader.ReadBoolean());
            else if (type == 2)
                return new SizeModulator(new(reader.ReadSingle(), reader.ReadSingle()), timer, canPassMeeting, priority, dupTag, reader.ReadBoolean(), reader.ReadBoolean());
            else if (type == 3)
                return new AttributeModulator(PlayerAttributeImpl.GetAttributeById(reader.ReadInt32()), timer, canPassMeeting, priority, dupTag, reader.ReadBoolean());
            else if (type == 4)
                return new FloatModulator(PlayerAttributeImpl.GetAttributeById(reader.ReadInt32()), reader.ReadSingle(), timer, canPassMeeting, priority, dupTag, reader.ReadBoolean());
            else if (type == 5)
                return new ColorModulator(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), timer, canPassMeeting, priority, dupTag, reader.ReadBoolean(), reader.ReadBoolean());

            return null!;
        });

        new RemoteProcessArgument<TranslatableTag>((writer, tag) => writer.Write(tag?.Id ?? int.MaxValue), reader => TranslatableTag.ValueOf(reader.ReadInt32())!);
        new RemoteProcessArgument<CommunicableTextTag>((writer, tag) => writer.Write(tag?.Id ?? int.MaxValue), reader => TranslatableTag.ValueOf(reader.ReadInt32())!);

        new RemoteProcessArgument<PlayerModInfo>((writer, player) => writer.Write(player?.PlayerId ?? byte.MaxValue), reader => (PlayerModInfo)NebulaGameManager.Instance?.GetPlayer(reader.ReadByte())!);
        new RemoteProcessArgument<GamePlayer>((writer, player) => writer.Write(player?.PlayerId ?? byte.MaxValue), reader => NebulaGameManager.Instance?.GetPlayer(reader.ReadByte())!);
        new RemoteProcessArgument<IPlayerlike>((writer, player) => writer.Write(player?.PlayerlikeId ?? int.MaxValue), reader => NebulaGameManager.Instance?.GetPlayerlike(reader.ReadInt32())!);
        new RemoteProcessArgument<Virial.Game.DeadBody>((writer, deadBody) => writer.Write(deadBody?.Id ?? -1), reader => ModSingleton<DeadBodyManager>.Instance.TryGetDeadBody(reader.ReadInt32(), out var d) ? d : null!);

        new RemoteProcessArgument<INebulaAchievement>((writer, achievement) => writer.Write((ulong)achievement!.Id.ComputeConstantLongHash()), (reader) => (NebulaAchievementManager.TryGetAchievement((long)reader.ReadUInt64(), out var ach) ? ach : null)!);

        new RemoteProcessArgument<DefinedAssignable>((writer, role) => { 
            writer.Write(role switch { DefinedRole => (byte)0, DefinedModifier => (byte)1, DefinedGhostRole => (byte)2, _ => byte.MaxValue });
            writer.Write(role?.Id ?? -1); 
        }, reader =>
        {
            var b = reader.ReadByte();
            var id = reader.ReadInt32();
            switch (b)
            {
                case 0:
                    return Roles.Roles.GetRole(id)!;
                case 1:
                    return Roles.Roles.GetModifier(id)!;
                case 2:
                    return Roles.Roles.GetGhostRole(id)!;
                default:
                    return null!;
            }
        });
        new RemoteProcessArgument<DefinedRole>((writer, role) => writer.Write(role?.Id ?? -1), reader => Roles.Roles.GetRole(reader.ReadInt32())!);
        new RemoteProcessArgument<DefinedGhostRole>((writer, role) => writer.Write(role?.Id ?? -1), reader => Roles.Roles.GetGhostRole(reader.ReadInt32())!);
        new RemoteProcessArgument<DefinedModifier>((writer, role) => writer.Write(role?.Id ?? -1), reader => Roles.Roles.GetModifier(reader.ReadInt32())!);

        new RemoteProcessArgument<GameEndDetail>((writer, detail) =>
        {
            if(detail == null)
            {
                writer.Write((int)0);
                return;
            }
            writer.Write(detail.Phases.Count);
            foreach(var phase in detail.Phases)
            {
                writer.Write(phase.Name.Id);
                writer.Write((int)phase.Winners.AsRawPattern);
                writer.Write(phase.Reasons.Count);
                foreach(var reason in phase.Reasons)
                {
                    writer.Write(reason.reason.Id);
                    writer.Write((int)reason.players.AsRawPattern);
                }
            }
        }, reader =>
        {
            GameEndDetail detail = new();
            var phases = reader.ReadInt32();
            for(int i = 0; i < phases; i++)
            {
                var nameId = reader.ReadInt32();
                var winners = reader.ReadInt32();
                var reasons = reader.ReadInt32();
                for(int j = 0; j < reasons; j++)
                {
                    var reasonId = reader.ReadInt32();
                    var players = (uint)reader.ReadInt32();
                    var tag = TranslatableTag.ValueOf(reasonId)!;
                    //受け取り側では対象プレイヤーを一人ずつ積み直す。
                    for (byte playerId = 0; playerId < 32; playerId++) if ((players & (1u << playerId)) != 0) detail.AddReason(playerId, tag);
                }
                detail.EndPhase(TranslatableTag.ValueOf(nameId)!, BitMasks.AsPlayer((uint)winners));
            }
            return detail;
        });

        new RemoteProcessArgument<PlayerControl>((writer, player) => writer.Write(player.AsBoolFast() ? player!.PlayerId : byte.MaxValue), reader => Helpers.GetPlayer(reader.ReadByte())!);
    }
}
public class RemoteProcessArgument<T> : RemoteProcessArgumentBase
{
    internal Action<MessageWriter, T?> Writer { get; private init; }
    internal Func<MessageReader, T> Reader { get; private init; }
    internal RemoteProcessArgument(Action<MessageWriter, T?> writer, Func<MessageReader, T> reader)
    {
        this.Writer = writer;
        this.Reader = reader;
        Protocol = this;
        Register(typeof(T), this);
    }
    
    override internal object ReadDynamic(MessageReader reader) => Reader.Invoke(reader)!;
    override internal void WriteDynamic(MessageWriter writer, object obj) => Writer.Invoke(writer, (T)obj);

    static private RemoteProcessArgument<T>? Protocol { get; set; }
    static public T Read(MessageReader reader) => Protocol!.Reader.Invoke(reader);
    static public void Write(MessageWriter writer, T? obj) => Protocol!.Writer.Invoke(writer, obj);

}

public static class RemoteProcessArgumentsHelpers
{
    //Note: 拡張メソッドよりインスタンスメソッドの方が優先して呼ばれる。

    public static void Write<T>(this MessageWriter writer, T obj) => RemoteProcessArgument<T>.Write(writer, obj);
    public static T ReadCustom<T>(this MessageReader reader) => RemoteProcessArgument<T>.Read(reader);

    public static void WriteIfNotNullCustom<T>(this MessageWriter writer, T? obj) where T : class
    {
        writer.Write(obj != null);
        if(obj != null) RemoteProcessArgument<T>.Write(writer, obj);
    }

    public static T? ReadIfNotNullCustom<T>(this MessageReader reader) where T : class
    {
        return reader.ReadBoolean() ? reader.ReadCustom<T>() : null;
    }
}

public static class RemoteProcessAsset
{
    static public (Action<MessageWriter, object>, Func<MessageReader, object>) GetProcess(Type type)
    {
        //配列の場合
        if (type.IsAssignableTo(typeof(Array)))
        {
            var elemType = type.GetElementType()!;
            var constructor = type.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == 1)!;

            var process = GetProcess(elemType);

            return ((writer, param) =>
            {
                var array = (param as Array)!;
                writer.Write(array.Length);
                for (int i = 0; i < array.Length; i++) process.Item1.Invoke(writer, array.GetValue(i)!);
            },
            (reader) =>
            {
                int length = reader.ReadInt32();
                var array = (constructor.Invoke([length]) as Array)!;
                for (int i = 0; i < length; i++) array.SetValue(process.Item2.Invoke(reader), i);
                return array;
            }
            );
        }

        //タプルの場合
        if (type.IsAssignableTo(typeof(ITuple)))
        {
            int count = 0;
            List<(Action<MessageWriter, object>, Func<MessageReader, object>)> processList = new();
            while (true)
            {
                //フィールドの型を取得し、適切なプロセスを取得する。 (入れ子状のタプルでも大丈夫)
                var field = type.GetField("Item" + (count + 1).ToString());
                if (field == null) break; //終端まで来たら終了
                processList.Add(GetProcess(field.FieldType));
                count++;
            }

            var processAry = processList.ToArray();
            var constructor = type.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == processAry.Length);
            if (constructor == null) throw new Exception("Can not Tuple Constructor");

            return ((writer, param) =>
            {
                ITuple tuple = (param as ITuple)!;
                for (int i = 0; i < processAry.Length; i++) processAry[i].Item1.Invoke(writer, tuple[i]!);
            },
             (reader) => constructor.Invoke(processAry.Select(p => p.Item2.Invoke(reader)).ToArray())
            );
        }

        //列挙型であった場合
        if (type.IsAssignableTo(typeof(Enum)))
        {
            var protocol = RemoteProcessArgumentBase.Get(Enum.GetUnderlyingType(type));
            return (protocol!.WriteDynamic, protocol.ReadDynamic);
        }

        //その他の型である場合
        {
            var protocol = RemoteProcessArgumentBase.Get(type);
            return (protocol!.WriteDynamic, protocol.ReadDynamic);
        }
    }

    public static void GetMessageTreater<Parameter>(out Action<MessageWriter, Parameter> sender, out Func<MessageReader, Parameter> receiver)
    {
        Type paramType = typeof(Parameter);

        var process = RemoteProcessAsset.GetProcess(paramType);

        sender = (writer, param) =>
        {
            process.Item1.Invoke(writer, param!);
        };
        receiver = (reader) =>
        {
            return (Parameter)process.Item2.Invoke(reader);
        };
    }
}

public class RemoteProcess<Parameter> : RemoteProcessBase
{
    public delegate void Process(Parameter parameter, bool isCalledByMe);

    protected Action<MessageWriter, Parameter> Sender { get; private set; }
    protected Func<MessageReader, Parameter> Receiver { get; private set; }
    protected Process Body { get; private set; }

    public RemoteProcess(string name, Action<MessageWriter, Parameter> sender, Func<MessageReader, Parameter> receiver, RemoteProcess<Parameter>.Process process, bool shouldBeReliable = true)
    : base(name, shouldBeReliable)
    {
        Sender = sender;
        Receiver = receiver;
        Body = process;
    }

    public RemoteProcess(string name, RemoteProcess<Parameter>.Process process, bool shouldBeReliable = true) : base(name, shouldBeReliable)  
    {
        Body = process;
        RemoteProcessAsset.GetMessageTreater<Parameter>(out var sender,out var receiver);
        Sender = sender;
        Receiver = receiver;
    }

    public virtual void Invoke(Parameter parameter)
    {
        RPCRouter.SendRpc(Name,Hash,(writer)=>Sender(writer,parameter),()=>Body.Invoke(parameter,true), ShouldBeReliable);
    }

    public virtual NebulaRPCInvoker GetInvoker(Parameter parameter)
    {
        return new NebulaRPCInvoker(Hash, (writer) => Sender(writer, parameter), () => Body.Invoke(parameter, true));
    }

    public void LocalInvoke(Parameter parameter)
    {
        Body.Invoke(parameter, true);
    }

    public override void Receive(MessageReader reader)
    {
        try
        {
            Body.Invoke(Receiver.Invoke(reader), false);
        }
        catch (Exception ex)
        {
            NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC (Received: {Name})\n" + ex.ToString());
        }
    }
}

public static class RemotePrimitiveProcess
{
    public static RemoteProcess<int> OfInteger(string name, RemoteProcess<int>.Process process) => new(name, (writer, message) => writer.Write(message), (reader) => reader.ReadInt32(), process);
    public static RemoteProcess<float> OfFloat(string name, RemoteProcess<float>.Process process) => new(name, (writer, message) => writer.Write(message), (reader) => reader.ReadSingle(), process);
    public static RemoteProcess<string> OfString(string name, RemoteProcess<string>.Process process) => new(name, (writer, message) => writer.Write(message), (reader) => reader.ReadString(), process);
    public static RemoteProcess<byte> OfByte(string name, RemoteProcess<byte>.Process process) => new(name, (writer, message) => writer.Write(message), (reader) => reader.ReadByte(), process);
    public static RemoteProcess<Vector2> OfVector2(string name, RemoteProcess<Vector2>.Process process) => new(name, (writer, message) => { writer.Write(message.x); writer.Write(message.y); }, (reader) => new(reader.ReadSingle(), reader.ReadSingle()), process);
    public static RemoteProcess<Vector3> OfVector3(string name, RemoteProcess<Vector3>.Process process) => new(name, (writer, message) => { writer.Write(message.x); writer.Write(message.y); writer.Write(message.z); }, (reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), process);
}

[NebulaRPCHolder]
public class CombinedRemoteProcess : RemoteProcessBase
{
    public static CombinedRemoteProcess CombinedRPC = new();
    CombinedRemoteProcess() : base("CombinedRPC", true) { }


    public override void Receive(MessageReader reader)
    {
        bool blockCheckWinning = reader.ReadBoolean();
        int num = reader.ReadInt32();

        using (blockCheckWinning ? WinCheckBlocker.CreateSection() : null)
        {

            for (int i = 0; i < num; i++)
            {
                int id = reader.ReadInt32();
                if (RemoteProcessBase.AllNebulaProcess.TryGetValue(id, out var rpc))
                {
                    rpc.Receive(reader);
                }
                else
                {
                    NebulaLogger.Instance.Error("RPC NotFound ID Error. id: " + id + " ,index: " + i + " ,length: " + num);
                    throw new Exception("Combined RPC Error");
                }
            }
        }
    }

    public void Invoke(bool blockCheckWinning, params NebulaRPCInvoker[] invokers)
    {
        RPCRouter.SendRpc(Name, Hash, (writer) =>
        {
            writer.Write(blockCheckWinning);
            writer.Write(invokers.Count(i=>!i.IsDummy));
            foreach (var invoker in invokers)
            {
                if (!invoker.IsDummy)
                    invoker.Invoke(writer);
                else
                    invoker.InvokeLocalSafely();
            }
        },
        () => { }, ShouldBeReliable);
    }
}

public class RemoteProcess : RemoteProcessBase
{
    public delegate void Process(bool isCalledByMe);
    private Process Body { get; set; }
    public RemoteProcess(string name, Process process, bool shouldBeReliable = true)
    : base(name, shouldBeReliable)
    {
        Body = process;
    }

    public void Invoke()
    {
        RPCRouter.SendRpc(Name, Hash, (writer) => { }, () => Body.Invoke(true), ShouldBeReliable);
    }

    public NebulaRPCInvoker GetInvoker()
    {
        return new NebulaRPCInvoker(Hash, (writer) => { }, () => Body.Invoke(true));
    }

    public override void Receive(MessageReader reader)
    {
        try
        {
            Body.Invoke(false);
        }
        catch (Exception ex)
        {
            NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC (Received: {Name})\n" + ex.ToString());
        }
    }
}

public class DivisibleRemoteProcess<Parameter, DividedParameter> : RemoteProcessBase
{
    public delegate void Process(DividedParameter parameter, bool isCalledByMe);

    private Func<Parameter, IEnumerator<DividedParameter>> Divider;
    private Action<MessageWriter, DividedParameter> DividedSender { get; set; }
    private Func<MessageReader, DividedParameter> Receiver { get; set; }
    private Process Body { get; set; }

    public DivisibleRemoteProcess(string name, Func<Parameter,IEnumerator<DividedParameter>> divider, Action<MessageWriter, DividedParameter> dividedSender, Func<MessageReader, DividedParameter> receiver, DivisibleRemoteProcess<Parameter, DividedParameter>.Process process)
    : base(name, true)
    {
        Divider = divider;
        DividedSender = dividedSender;
        Receiver = receiver;
        Body = process;
    }

    public DivisibleRemoteProcess(string name, Func<Parameter, IEnumerator<DividedParameter>> divider, DivisibleRemoteProcess<Parameter, DividedParameter>.Process process)
    : base(name, true)
    {
        Divider = divider;
        RemoteProcessAsset.GetMessageTreater<DividedParameter>(out var sender,out var receiver);
        DividedSender = sender;
        Receiver = receiver;
        Body = process;
    }

    public void Invoke(Parameter parameter)
    {
        void dividedSend(DividedParameter param)
        {
            RPCRouter.SendRpc(Name, Hash, (writer) => DividedSender(writer, param), () => Body.Invoke(param, true), true);
        }
        var enumerator = Divider.Invoke(parameter);
        while (enumerator.MoveNext()) dividedSend(enumerator.Current);
    }

    public void LocalInvoke(Parameter parameter)
    {
        var enumerator = Divider.Invoke(parameter);
        while (enumerator.MoveNext()) Body.Invoke(enumerator.Current, true);
    }

    public override void Receive(MessageReader reader)
    {
        try
        {
            Body.Invoke(Receiver.Invoke(reader), false);
        }
        catch (Exception ex)
        {
            NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC (Received: {Name})\n" + ex.ToString());
        }
    }
}

file class MessageTreaters
{
    const int MessageLength = 32384;
    static MessageWriter writer = new((int)MessageLength);
    static MessageReader reader = new();


    static public MessageWriter GetWriter()
    {
        writer.Initialize();
        return writer;
    }

    static public MessageReader GetReader(byte[] message)
    {
        reader.InitializeWith(message);
        return reader;
    }

}
//内部で800Byteずつに分割して送信するRPCを作成する。ダミーのMessageWriterとMessageReaderを作成すれば、既存のReader等が使用できそう。メッセージ自体はバイト列と分割数、自身の位置を含めれば十分。
public class LongRemoteProcess<Parameter> : RemoteProcess<Parameter>
{
    private class CachedMessage
    {
        public ushort Id;
        public byte[] Data;
        public bool[] Flags;
        public float Time;

        public bool Check(int length, int num) => Data.Length == length && Flags.Length == num;

        public CachedMessage(ushort id, int messageLength, int packetsLength, float time) {
            this.Id = id;
            this.Data = new byte[messageLength];
            this.Flags = new bool[packetsLength];
            this.Time = time;
        }
    }

    static private byte availableCacheId = 0;
    const int MessageLengthPerPacket = 800;
    static private ushort GetAvailableCacheId() => (ushort)((int)PlayerControl.LocalPlayer.PlayerId | ((int)(availableCacheId++) << 8));

    private List<CachedMessage> cached = [];

    public LongRemoteProcess(string name, Action<MessageWriter, Parameter> sender, Func<MessageReader, Parameter> receiver, RemoteProcess<Parameter>.Process process)
    : base(name, sender, receiver, process, true)
    {
    }

    public LongRemoteProcess(string name, RemoteProcess<Parameter>.Process process) : base(name, process, true)
    {
    }

    public override void Invoke(Parameter parameter)
    {
        var writer = MessageTreaters.GetWriter();
        this.Sender(writer, parameter);
        var length = writer.Length;
        var byteArray = writer.Message.ToArray();
        var id = GetAvailableCacheId();

        //分割数
        var num = length / MessageLengthPerPacket;
        bool lastIsNotFull = length % MessageLengthPerPacket != 0;
        if (lastIsNotFull) num++;


        for (int i = 0; i < num; i++)
        {
            int copiedI = i;
            
            Action localProcess = copiedI == num - 1 ? () => Body.Invoke(parameter, true) : () => { };
            RPCRouter.SendRpc(Name, Hash, (writer) =>
            {
                writer.Write(id);
                writer.Write(length);
                writer.Write(num);
                writer.Write(copiedI);
                writer.Write(byteArray, copiedI * MessageLengthPerPacket, (copiedI != num - 1 || !lastIsNotFull) ? MessageLengthPerPacket : (length % MessageLengthPerPacket));
            }, localProcess, ShouldBeReliable);
        }
    }

    public override NebulaRPCInvoker GetInvoker(Parameter parameter) => throw new NotImplementedException("LongRemoteProcess does not support Invoker for delayed invocation.");

    public override void Receive(MessageReader reader)
    {
        try
        {
            var currentTime = Time.time;
            cached.RemoveAll(c => c.Time + 10f < currentTime);

            var id = reader.ReadUInt16();
            var length = reader.ReadInt32();
            var num = reader.ReadInt32();
            var index = reader.ReadInt32();
            bool lastIsNotFull = length % MessageLengthPerPacket != 0;

            var currentLength = (index != num - 1 || !lastIsNotFull) ? MessageLengthPerPacket : (length % MessageLengthPerPacket);

            var cache = cached.FirstOrDefault(c => c.Id == id);
            if(cache == null)
            {
                cache = new CachedMessage(id, length, num, currentTime);
                cached.Add(cache);
            }

            if(!cache.Check(length, num))
            {
                NebulaAPI.Logging.DefaultLogger.Error($"Unmatched RPC Header (Received: {Name})");
                return;
            }

            byte[] bytes = reader.ReadBytes(currentLength);
            Array.Copy(bytes, 0, cache.Data, index * MessageLengthPerPacket, currentLength);
            cache.Flags[index] = true;

            if (cache.Flags.All(f => f))
            {
                cached.Remove(cache);
                var messageReader = MessageTreaters.GetReader(cache.Data);
                Body.Invoke(Receiver.Invoke(messageReader), false);
            }
        }
        catch (Exception ex)
        {
            NebulaAPI.Logging.DefaultLogger.Error($"Error in RPC (Received: {Name})\n" + ex.ToString());
        }
    }
}

public static class QueryRPC
{
    public static RemoteProcess<QueryParameter> Generate<QueryParameter, AnswerParameter>(string name, Predicate<QueryParameter> predicate, Func<QueryParameter, AnswerParameter> onAsked, RemoteProcess<AnswerParameter>.Process process)
    {
        var answerRpc = new RemoteProcess<AnswerParameter>(name + "Answer", process);
        return new RemoteProcess<QueryParameter>(name, (q, _) =>
        {
            if (predicate.Invoke(q)) answerRpc.Invoke(onAsked.Invoke(q));
        });        
    }
}


[NebulaRPCHolder]
public static class RoleRPC
{
    public class Definition
    {
        private Definition(int id){
            this.Id = id;
        }

        static public Definition Get<Ability>(string id, Action<Ability, int, bool> action, Predicate<Ability>? predicate) where Ability : IPlayerAbility => new(RegisterAction(id, action, predicate));        
        private int Id;
        public void RpcSync(GamePlayer player, int number) => RoleRPC.RpcSync(Id, player, number);
    }

    static public Definition Get<Ability>(string id, Action<Ability, int, bool> action, Predicate<Ability>? predicate = null) where Ability : IPlayerAbility => Definition.Get(id, action, predicate);

    public delegate void SyncRoleArgAction(int number, GamePlayer player, bool calledByMe);
    static private readonly Dictionary<int, SyncRoleArgAction> actions = [];
    static private void ActionInternal<Ability>(GamePlayer player, int num, Action<Ability, int, bool> action, Predicate<Ability> predicate, bool calledByMe)
    {
        foreach(var a in player.AllAbilities)
        {
            if(a is Ability ability && (predicate?.Invoke(ability) ?? true))
            {
                action.Invoke(ability, num, calledByMe);
                break;
            }
        }
    }

    static private int RegisterAction<Ability>(string id, Action<Ability, int, bool> action, Predicate<Ability>? predicate) where Ability : IPlayerAbility
    {
        var hash = id.ComputeConstantHash();
        if (actions.ContainsKey(hash)) NebulaLogger.Instance.Error("Duplicated role argument sync message: " + id + " (Hash: " + hash +")");
        actions[hash] = (num, player, calledByMe) => ActionInternal<Ability>(player, num, action, predicate, calledByMe);
        NebulaLogger.Instance.Message("Registered role argument sync message: " + id + " (Hash: " + hash + ")");
        return hash;
    }

    static private readonly RemoteProcess<(int id, int num, GamePlayer player)> RpcSyncArgument = new("SyncRoleArgument", (message, calledByMe) =>
    {
        if(actions.TryGetValue(message.id, out var action))
        {
            action.Invoke(message.num, message.player, calledByMe);
        }
        else
        {
            NebulaLogger.Instance.Error("Unknown role argument sync message: " + message.id);
        }
    });

    static private void RpcSync(int id, GamePlayer player, int number) => RpcSyncArgument.Invoke((id, number, player));
}
[NebulaRPCHolder]
public static class PropertyRPC
{
    record PropertyRequest
    {
        public RequestType type;
        public Action<object>? Callback;
        public Action? ErrorCallback;
    }

    public enum RequestType
    {
        Byte,
        Integer,
        Float,
        IntegerArray,
        FloatArray,
        ByteArray,
        String,
    }
    private static Dictionary<RequestType, Type> RequestTypeMap = new Dictionary<RequestType, Type>() {
        { RequestType.Byte, typeof(byte) },
        { RequestType.Integer, typeof(int) },
        { RequestType.Float, typeof(float) },
        { RequestType.ByteArray, typeof(byte[])},
        { RequestType.IntegerArray, typeof(int[]) },
        { RequestType.FloatArray, typeof(float[]) },
        { RequestType.String, typeof(string) }
    };
    private static Dictionary<int, PropertyRequest> MyRequests = new();

    private static RemoteProcess<(int requestId, bool isSuccess, RequestType type, object obj)> RpcPropertyReply = new(
        "PropertyReply",
        (writer, message) => {
            var objWriter = RemoteProcessAsset.GetProcess(RequestTypeMap[message.type]).Item1;
            writer.Write(message.requestId);
            writer.Write(message.isSuccess);
            objWriter.Invoke(writer, message.obj);
        },
        (reader) => {
            var requestId = reader.ReadInt32();
            var isSuccess = reader.ReadBoolean();
            if (MyRequests.TryGetValue(requestId, out var request))
            {
                if (isSuccess)
                {
                    var objReader = RemoteProcessAsset.GetProcess(RequestTypeMap[request.type]).Item2;
                    request.Callback?.Invoke(objReader.Invoke(reader));
                }
                else
                {
                    request.ErrorCallback?.Invoke();
                }
                MyRequests.Remove(requestId);
            }
            return (0, false, RequestType.Integer, null!);
        },
        (_, _) => { }
        );

    private static RemoteProcess<(byte targetId, int requestId, string propertyId, RequestType type)> RpcPropertyRequest = new(
        "PropertyRequest",
        (message, _)=>{
            if (!AmongUsLLImpl.TryGetLocalPlayer(out var localPlayer)) return;

            if(message.targetId == localPlayer.PlayerId)
            {
                var property = PropertyManager.GetProperty(message.propertyId);
                if(property == null)
                {
                    RpcPropertyReply.Invoke((message.requestId, false, RequestType.Integer, null!));
                    return;
                }

                switch (message.type)
                {
                    case RequestType.Byte:
                        RpcPropertyReply.Invoke((message.requestId, true, RequestType.Byte, property.GetByte()));
                        break;
                    case RequestType.ByteArray:
                        RpcPropertyReply.Invoke((message.requestId, true, RequestType.ByteArray, property.GetByteArray()));
                        break;
                    case RequestType.Integer:
                        RpcPropertyReply.Invoke((message.requestId, true, RequestType.Integer, property.GetInteger()));
                        break;
                    case RequestType.IntegerArray:
                        RpcPropertyReply.Invoke((message.requestId, true, RequestType.IntegerArray, property.GetIntegerArray()));
                        break;
                    case RequestType.Float:
                        RpcPropertyReply.Invoke((message.requestId, true, RequestType.Float, property.GetFloat()));
                        break;
                    case RequestType.String:
                        RpcPropertyReply.Invoke((message.requestId, true, RequestType.String, property.GetString()));
                        break;
                    default:
                        RpcPropertyReply.Invoke((message.requestId, false, RequestType.Integer, null!));
                        break;
                }
            }
        }
    );

    private static IEnumerator CoGetProperty(byte targetPlayerId, string propertyId, RequestType propertyType, Action<object>? callBack, Action? errorAction, float timeOut = 2f)
    {
        int id = System.Random.Shared.Next(int.MaxValue >> 1);
        PropertyRequest request = new() { Callback = callBack, ErrorCallback = errorAction, type = propertyType };
        MyRequests[id] = request;

        RpcPropertyRequest.Invoke((targetPlayerId, id, propertyId, propertyType));

        float time = UnityEngine.Time.time;
        while (MyRequests.ContainsKey(id) && time + timeOut > UnityEngine.Time.time)
        {
            yield return null;
        }

        //時間内に返事が来なかった場合はエラーとして扱う
        if (MyRequests.Remove(id, out var timedOut))
        {
            NebulaAPI.Logging.DefaultLogger.Warning($"Property request timed out. (target: {targetPlayerId}, property: {propertyId}, timeout: {timeOut}s)");
            try
            {
                timedOut.ErrorCallback?.Invoke();
            }
            catch (Exception ex)
            {
                NebulaAPI.Logging.DefaultLogger.Error($"Error in the error callback of a property request. (property: {propertyId})\n" + ex.ToString());
            }
        }

        yield break;
    }

    public static IEnumerator CoGetProperty<T>(byte targetPlayerId, string propertyId, Action<T>? callBack, Action? errorCallBack, float timeOut = 2f) =>
        CoGetProperty(targetPlayerId, propertyId, RequestTypeMap.First(entry=>entry.Value == typeof(T)).Key, (obj)=>callBack?.Invoke((T)obj), errorCallBack, timeOut);
}

public class RPCScheduler
{
    public enum RPCTrigger
    {
        PreMeeting,
        AfterMeeting
    }

    private Dictionary<RPCTrigger, List<NebulaRPCInvoker>> allDic = new();
    public void Schedule(RPCTrigger trigger, NebulaRPCInvoker invoker)
    {
        List<NebulaRPCInvoker>? list;
        if (!allDic.TryGetValue(trigger, out list))
        {
            list = new();
            allDic[trigger] = list;
        }

        list?.Add(invoker);
    }

    public void Execute(RPCTrigger trigger)
    {
        if(allDic.TryGetValue(trigger,out var list))
        {
            Debug.Log($"Execute RPC ({list.Count})");
            CombinedRemoteProcess.CombinedRPC.Invoke(false, list.ToArray());
            allDic.Remove(trigger);
        }
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
class NebulaRPCInGameHandlerPatch
{
    static public void ReceiveMessage(Hazel.MessageReader reader)
    {
        var virialReadaer = MessageReader.Get(reader);
        int id = virialReadaer.ReadInt32();
        try
        {
            if (RemoteProcessBase.AllNebulaProcess.TryGetValue(id, out var rpc))
            {
                rpc.Receive(virialReadaer);
            }
            else
            {
                NebulaLogger.Instance.Error("RPC NotFound Error. id: " + id);
                throw new Exception("RPC Error Occurred. (Not found: " + id + ")");
            }
        }
        finally
        {
            virialReadaer.End();
        }
    }


    static bool Prefix([HarmonyArgument(0)] byte callId, [HarmonyArgument(1)] Hazel.MessageReader reader)
    {
        switch (callId)
        {
            case 128:
                ReceiveMessage(reader);
                return false;
            case NebulaAuthProtocol.AuthCallId:
                NoSAuth.ReceiveAuth(reader);
                return false;

            case NebulaAuthProtocol.ResultCallId:
                NoSAuth.ReceiveResult(reader);
                return false;

            case NebulaAuthProtocol.RoomCallId:
                PublicRoomService.Receive(reader);
                return false;

            case NebulaAuthProtocol.MessageCallId:
                ServerNotification.Receive(reader);
                return false;
        }
        return true;
    }
}
