using System;
using UnityEngine;
namespace Commonspoly.Core.Board {
 public enum TileCategory { Resource, InalienableCommon, Special, Situation, Corner, AgoraEntry, AgoraCenter }
 public enum GoodType { Health, Urban, Knowledge, Environment }
 public enum GoodState { Private, Public, Common }
 public enum SpecialTileType { None, Start, Assembly, Bureaucracy, TragedyOfCommons, Crowdfunding, Bank, Casino, DetentionCenter }
 public enum AgoraColumn { None, Bottom, Right, Top, Left, Center }
 [Serializable] public sealed class TileDefinition {
  public int Id; public string Code; public string DisplayName; public TileCategory Category;
  public GoodType? GoodType; public GoodState? InitialState; public SpecialTileType SpecialType;
  public AgoraColumn Column; public int ColumnIndex; public Vector2 BoardPosition; public Vector2 Size;
  [TextArea(2,5)] public string Description;
  public TileDefinition(int id,string code,string name,TileCategory category,float x,float z,float w,float d,string description,
   GoodType? good=null,GoodState? state=null,SpecialTileType special=SpecialTileType.None,AgoraColumn column=AgoraColumn.None,int columnIndex=0) {
   Id=id;Code=code;DisplayName=name;Category=category;BoardPosition=new Vector2(x,z);Size=new Vector2(w,d);
   Description=description;GoodType=good;InitialState=state;SpecialType=special;Column=column;ColumnIndex=columnIndex;
  }
 }
}