namespace Commonspoly.Core.Domain
{
    public enum GoodType { Health, Urban, Knowledge, Environment }
    public enum GoodState { Private, Public, Common }
    public enum TileCategory { Resource, InalienableCommon, Special, Situation, Corner, AgoraEntry, AgoraCenter }
    public enum SpecialTileType { None, Start, Assembly, Bureaucracy, TragedyOfCommons, Crowdfunding, Bank, Casino, DetentionCenter }
    public enum ControllerType { Human, Bot }
    public enum DifficultyLevel { MadMax, InTransition, Comunlandia }
    public enum RulesetMode { Official, Expanded }
    public enum GamePhase { Title, Setup, GlobalCard, PlayerTurnReady, DiceRolling, MoveAnimating, TileActionDecision, AgoraCouncil, SpeculatorTurn, RoundTransition, GameOver }
    public enum GameResult { None, Victory, Draw, Defeat }
    public enum GameMode { Solo, LocalMultiplayer, OnlineMultiplayer }
}
