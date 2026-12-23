using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Mod(byte what, Vector3 with, RpcInfo info = default)
    {
        if (Sane(with)) GillaMods.Got((GillaMods.Do)what, with);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_ModShow(byte what, Vector3 at, RpcInfo info = default)
    {
        if (Sane(at)) GillaMods.Show((GillaMods.Fx)what, at);
    }
}
