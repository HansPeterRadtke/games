#include "WorkshopPawn.h"
#include "GameCoreWorldComponent.h"
#include "Camera/CameraComponent.h"
#include "Components/InputComponent.h"
#include "Components/SceneComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/Engine.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "UObject/ConstructorHelpers.h"
#include "GameFramework/SpringArmComponent.h"
#include "UnrealClient.h"
#include "Misc/Paths.h"

AWorkshopPawn::AWorkshopPawn()
{
    PrimaryActorTick.bCanEverTick = true;
    AutoPossessPlayer = EAutoReceiveInput::Player0;
    Root = CreateDefaultSubobject<USceneComponent>(TEXT("WorkshopRoot"));
    SetRootComponent(Root);
    GameCore = CreateDefaultSubobject<UGameCoreWorldComponent>(TEXT("SharedSimulation"));
    // Input is submitted in Pawn::Tick; force the component simulation to
    // advance afterwards so a key press affects the current simulation frame.
    GameCore->PrimaryComponentTick.AddPrerequisite(this, PrimaryActorTick);
    // A visible first-party player marker makes movement and jumping legible
    // in the standalone project without changing shared-core collision.
    PlayerVisual = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("PlayerVisual"));
    PlayerVisual->SetupAttachment(Root);
    PlayerVisual->SetRelativeLocation(FVector(0.f, 0.f, 85.f));
    PlayerVisual->SetRelativeScale3D(FVector(.45f, .45f, .9f));
    PlayerVisual->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    static ConstructorHelpers::FObjectFinder<UStaticMesh> PlayerSphere(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
    if (PlayerSphere.Succeeded()) PlayerVisual->SetStaticMesh(PlayerSphere.Object);
    CameraBoom = CreateDefaultSubobject<USpringArmComponent>(TEXT("CameraBoom"));
    CameraBoom->SetupAttachment(Root);
    CameraBoom->TargetArmLength = 480.f;
    // Aim at the character's upper body rather than the shared-core ground
    // origin, while leaving gameplay movement and collision untouched.
    CameraBoom->SocketOffset = FVector(0.f, 0.f, 105.f);
    CameraBoom->SetRelativeRotation(FRotator(-27.f, 0.f, 0.f));
    CameraBoom->bDoCollisionTest = false;
    Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("FollowCamera"));
    Camera->SetupAttachment(CameraBoom, USpringArmComponent::SocketName);
    Camera->bUsePawnControlRotation = false;
}

void AWorkshopPawn::BeginPlay()
{
    Super::BeginPlay();
    // Dynamic material instances are runtime objects: create them only after
    // actor components have initialized, never in the CDO constructor.
    if (PlayerVisual) {
        if (UMaterialInstanceDynamic* PlayerMaterial = PlayerVisual->CreateAndSetMaterialInstanceDynamic(0)) {
            PlayerMaterial->SetVectorParameterValue(TEXT("Color"), FLinearColor(0.10f, 0.62f, 0.95f));
        }
    }
    // Show actual controls in the playable world; no external UI assets needed.
    if (GEngine) GEngine->AddOnScreenDebugMessage(-1, 10.f, FColor::Cyan,
        TEXT("WASD/arrows: move | Space: jump | E: collect | F5/F9: save/load | F12: screenshot"));
}

void AWorkshopPawn::SetupPlayerInputComponent(UInputComponent* Input)
{
    Super::SetupPlayerInputComponent(Input);
    check(Input);
    Input->BindAxis(TEXT("MoveForward"), this, &AWorkshopPawn::InputForward);
    Input->BindAxis(TEXT("MoveRight"), this, &AWorkshopPawn::InputRight);
    Input->BindAction(TEXT("Jump"), IE_Pressed, this, &AWorkshopPawn::InputJump);
    Input->BindAction(TEXT("Interact"), IE_Pressed, this, &AWorkshopPawn::InputInteract);
    Input->BindAction(TEXT("Save"), IE_Pressed, this, &AWorkshopPawn::InputSave);
    Input->BindAction(TEXT("Load"), IE_Pressed, this, &AWorkshopPawn::InputLoad);
    Input->BindAction(TEXT("Screenshot"), IE_Pressed, this, &AWorkshopPawn::InputScreenshot);
}

void AWorkshopPawn::Tick(float DeltaSeconds)
{
    Super::Tick(DeltaSeconds);
    // Feed the current analog intent to the shared simulation every frame.
    // The bridge clamps the vector and advances fixed 60Hz steps itself.
    if (GameCore) GameCore->SubmitMove(FVector(Forward, Right, 0.f));
    // Persistent objective feedback comes from authoritative shared-core state,
    // not from whether the presentation sphere happened to be visible.
    if (GEngine && GameCore) {
        const bool Collected = GameCore->IsArtifactCollected();
        const float Distance = GameCore->ArtifactDistanceMeters();
        const FString Objective = Collected
            ? TEXT("Objective complete: artifact collected")
            : (GameCore->CanCollectArtifact()
                ? TEXT("Artifact within reach - press E to collect")
                : (Distance >= 0.f
                    ? FString::Printf(TEXT("Objective: artifact %.1f m %s - move closer"),
                        Distance, *GameCore->ArtifactCompassHint())
                    : TEXT("Objective: find the glowing artifact and press E")));
        GEngine->AddOnScreenDebugMessage(175001, 0.2f,
            Collected ? FColor::Green : FColor::Cyan, Objective);
    }
}
void AWorkshopPawn::InputForward(float Value) { Forward = Value; }
void AWorkshopPawn::InputRight(float Value) { Right = Value; }
void AWorkshopPawn::InputJump() { if (GameCore) GameCore->SubmitJump(); }
void AWorkshopPawn::InputInteract()
{
    const bool Collected = GameCore && GameCore->Interact(gamecore::WorldSliceLayout::ArtifactId);
    if (GEngine) GEngine->AddOnScreenDebugMessage(-1, 3.f, Collected ? FColor::Green : FColor::Yellow,
        Collected ? TEXT("Artifact collected") : TEXT("No artifact in range or already collected"));
}
void AWorkshopPawn::InputSave()
{
    const bool Saved = GameCore && GameCore->SaveWorld();
    if (GEngine) GEngine->AddOnScreenDebugMessage(-1, 3.f, Saved ? FColor::Green : FColor::Red,
        Saved ? TEXT("World saved") : TEXT("World save failed"));
}
void AWorkshopPawn::InputLoad()
{
    const bool Loaded = GameCore && GameCore->LoadWorld();
    if (GEngine) GEngine->AddOnScreenDebugMessage(-1, 3.f, Loaded ? FColor::Green : FColor::Red,
        Loaded ? TEXT("World restored") : TEXT("World load failed or no save exists"));
}

void AWorkshopPawn::InputScreenshot()
{
    // Capture the real viewport when the standalone UE project runs. This
    // requests a screenshot; a separate acceptance job must verify its bytes.
    const FString Target = FPaths::ProjectSavedDir() / TEXT("Screenshots/WorkshopGameplay.png");
    FScreenshotRequest::RequestScreenshot(Target, false, false);
    if (GEngine) GEngine->AddOnScreenDebugMessage(-1, 3.f, FColor::Cyan,
        TEXT("Gameplay screenshot requested (F12)"));
}
