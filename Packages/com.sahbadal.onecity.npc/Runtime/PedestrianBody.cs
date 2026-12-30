using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OneCity.Npc
{
    /// <summary>
    /// The visible character. If its Animator has a float named "Speed", it receives metres per second.
    /// A float named "Offset" gets a random value from 0 to 1, so that people do not move in step.
    /// While a person does something, the bool named in the NPC Action or Place Type is on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PedestrianBody : MonoBehaviour
    {
        private const float SpeedSmoothing = 0.12f;
        private const float MaxHeadTurn = 70f;
        private const float HeadTurnSpeed = 6f;
        private const float NormalHeadHeight = 1.53f;
        private const float BowDegrees = 28f;

        private static readonly int s_speed = Animator.StringToHash("Speed");
        private static readonly int s_offset = Animator.StringToHash("Offset");

        private readonly HashSet<int> _bools = new HashSet<int>();
        private Animator _animator;
        private Renderer[] _renderers;
        private ShadowCastingMode[] _shadows;
        private AnimatorCullingMode _culling;
        private Detail _detail = Detail.Full;
        private float _animationInterval;
        private float _animationTime;
        private bool _isNew = true;
        private bool _hasSpeed;
        private bool _hasOffset;
        private bool _isGreeting;
        private string _shownAnimation = "";

        private Transform _head;
        private Vector3 _lookTarget;
        private float _lookWeight;
        private bool _isLooking;
        private Quaternion _headRest;

        private readonly Dictionary<GameObject, CarriedProp> _props = new Dictionary<GameObject, CarriedProp>();
        private ArmReach _leftArm;
        private ArmReach _rightArm;
        private float _size = 1f;
        private float _scale = 1f;
        private Vector3 _ownScale;
        private ClothColours _clothes;
        private CarriedProp _prop;
        private bool _usesProp;
        private GameObject _propSource;
        private bool _isSitting;
        private int _shownReactions;

        internal PlayerAttention Attention;
        internal float Walked;

        private CapsuleCollider _solid;
        private bool _hasOwnCollider;
        internal int CharacterIndex { get; set; }
        internal float Scale => _scale;

        /// <summary>Just above the head.</summary>
        internal Vector3 SpeechPoint => (_head != null ? _head.position : transform.position + Vector3.up * (NormalHeadHeight * _scale))
            + Vector3.up * (0.36f * _size * _scale);

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _head = FindHead();
            _ownScale = transform.localScale;
            if (_animator != null && _head != null)
                _size = Mathf.Clamp((_head.position.y - transform.position.y) / NormalHeadHeight, 0.4f, 1.5f);
            _leftArm = ArmReach.Find(_animator, false, _size);
            _rightArm = ArmReach.Find(_animator, true, _size);
            if (_head != null)
                _headRest = _head.localRotation;
            if (_animator == null)
                return;

            if (!_animator.isInitialized)
                _animator.Rebind();
            _animator.applyRootMotion = false;
            // Kept while hidden, so that nothing is forgotten when the level of detail changes.
            _animator.keepAnimatorStateOnDisable = true;
            _culling = _animator.cullingMode;
            _renderers = GetComponentsInChildren<Renderer>();
            _shadows = System.Array.ConvertAll(_renderers, part => part.shadowCastingMode);
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                _hasSpeed |= parameter.nameHash == s_speed && parameter.type == AnimatorControllerParameterType.Float;
                _hasOffset |= parameter.nameHash == s_offset && parameter.type == AnimatorControllerParameterType.Float;
                if (parameter.type == AnimatorControllerParameterType.Bool)
                    _bools.Add(parameter.nameHash);
            }
        }

        private void OnEnable()
        {
            _isNew = true;
            if (_hasOffset)
                _animator.SetFloat(s_offset, Random.value);
        }

        /// <summary>Makes this body look like one certain person.</summary>
        internal void BecomePerson(Resident resident, PedestrianSettings settings)
        {
            _scale = settings.PeopleSize;
            transform.localScale = _ownScale * _scale;
            if (_leftArm != null)
                _leftArm.Scale = _scale;
            if (_rightArm != null)
                _rightArm.Scale = _scale;
            if (_animator == null)
                return;
            _clothes ??= new ClothColours(_renderers, settings.ClothNames);
            _clothes.Dress(resident.Look, settings.ClothColours);
        }

        /// <summary>Only near the player, because moving colliders cost time.</summary>
        internal void SetSolid(bool isSolid)
        {
            const float width = 0.46f;
            const float height = 1.7f;
            if (_solid == null)
            {
                if (!isSolid || _hasOwnCollider)
                    return;
                _hasOwnCollider = GetComponentInChildren<Collider>() != null;
                if (_hasOwnCollider)
                    return;
                var body = gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                _solid = gameObject.AddComponent<CapsuleCollider>();
                float unscale = 1f / Mathf.Max(0.001f, _ownScale.y);
                _solid.radius = width * 0.5f * unscale;
                _solid.height = height * _size * unscale;
                _solid.center = Vector3.up * (_solid.height * 0.5f);
            }
            if (_solid.enabled != isSolid)
                _solid.enabled = isSolid;
        }

        /// <summary>Ends every animation. Needed before the body is switched off, because the Animator remembers.</summary>
        internal void Rest()
        {
            if (_prop != null)
                _prop.PutAwayAtOnce();
            if (_animator == null || !gameObject.activeSelf)
                return;
            SetAnimation("");
            SetGreeting(false);
        }

        /// <param name="farAnimationRate">Times per second that a body with low detail moves its arms and legs.</param>
        internal void SetDetail(Detail detail, float farAnimationRate)
        {
            _animationInterval = 1f / farAnimationRate;
            if (detail == _detail)
                return;
            _detail = detail;
            if (_animator == null)
                return;

            // With low detail this script moves the Animator, less often than once per frame.
            bool isFull = detail == Detail.Full;
            _animator.enabled = isFull;
            _animator.cullingMode = isFull ? _culling : AnimatorCullingMode.AlwaysAnimate;
            _animationTime = Random.value * _animationInterval;
            for (int i = 0; i < _renderers.Length; i++)
            {
                // Uses the simpler shapes that Unity made at import earlier than usual.
                _renderers[i].meshLodSelectionBias = isFull ? 0f : 1f;
                _renderers[i].shadowCastingMode = isFull ? _shadows[i] : ShadowCastingMode.Off;
                if (_renderers[i] is SkinnedMeshRenderer skin)
                    skin.quality = isFull ? SkinQuality.Auto : SkinQuality.Bone2;
            }
        }

        /// <param name="prop">What the person holds, or null.</param>
        /// <param name="usesProp">Doing something with it now, not only carrying it.</param>
        internal void Show(in Pedestrian person, string animation, bool isSitting, bool isGreeting, GameObject prop, bool usesProp)
        {
            if (person.IsInside == gameObject.activeSelf)
            {
                Rest();
                gameObject.SetActive(!person.IsInside);
            }
            if (person.IsInside)
                return;

            transform.SetPositionAndRotation(person.Position, Quaternion.LookRotation(person.Forward));
            if (_hasSpeed && _isNew)
                _animator.SetFloat(s_speed, person.Speed / _scale);
            else if (_hasSpeed)
                _animator.SetFloat(s_speed, person.Speed / _scale, SpeedSmoothing, Time.deltaTime);
            _isNew = false;
            _isSitting = isSitting;
            _usesProp = usesProp;
            ShowProp(prop);

            if (_animator == null)
            {
                ShowCapsule(animation, isSitting, isGreeting);
                return;
            }

            SetAnimation(animation);
            // Separate from the rest, so that someone can greet while sitting or walking.
            SetGreeting(isGreeting);
            if (_detail == Detail.Low)
                AnimateNowAndThen();
        }

        // Something in the hand, such as a phone, a bag or an umbrella. One thing is put away before the next comes out.
        private void ShowProp(GameObject wanted)
        {
            if (wanted != null && wanted != _propSource && (_prop == null || _prop.IsPutAway))
            {
                if (!_props.TryGetValue(wanted, out _prop))
                {
                    GameObject created = Instantiate(wanted, transform);
                    if (!created.TryGetComponent(out _prop))
                        _prop = created.AddComponent<CarriedProp>();
                    _prop.PutAwayAtOnce();
                    _props.Add(wanted, _prop);
                }
                _propSource = wanted;
            }
            if (_prop != null)
                _prop.Hold(wanted != null && wanted == _propSource);
        }

        // After the Animator, so that the hand and the prop stay together.
        private void MoveProp()
        {
            if (_prop == null || !_prop.gameObject.activeSelf)
                return;
            _prop.Move(transform, _prop.IsLeftHand ? _leftArm : _rightArm, _size, _isSitting, _usesProp,
                _usesProp && _bools.Contains(Animator.StringToHash(_shownAnimation)), Time.deltaTime);
        }

        /// <summary>True once each time the person starts to react to an event.</summary>
        internal bool HasNewReaction(in Pedestrian person, bool isNewBody)
        {
            bool isNew = !isNewBody && person.ReactionCount != _shownReactions;
            _shownReactions = person.ReactionCount;
            return isNew;
        }

        private void AnimateNowAndThen()
        {
            _animationTime += Time.deltaTime;
            if (_animationTime < _animationInterval || !IsVisible())
                return;
            // After a while out of view the rest does not matter.
            _animator.Update(Mathf.Min(_animationTime, 0.5f));
            _animationTime = 0f;
        }

        internal bool IsVisible()
        {
            if (_renderers == null)
                return true;
            foreach (Renderer part in _renderers)
            {
                if (part.isVisible)
                    return true;
            }
            return _renderers.Length == 0;
        }

        /// <summary>Turns the head towards a point, or back to normal when there is nothing to look at.</summary>
        internal void LookAt(bool isLooking, Vector3 target)
        {
            _isLooking = isLooking;
            if (isLooking)
                _lookTarget = target;
        }

        // After the Animator has posed the head for this frame.
        private void LateUpdate()
        {
            MoveProp();
            TurnHead();
        }

        private void TurnHead()
        {
            // The Animator must reset the head every frame, or turning it would wind it up.
            if (_head == null || (_animator != null && (_detail != Detail.Full || !IsVisible())))
                return;

            _lookWeight = Mathf.MoveTowards(_lookWeight, _isLooking ? 1f : 0f, Time.deltaTime * HeadTurnSpeed * 0.5f);
            if (_animator == null)
                _head.localRotation = _headRest;
            else if (_prop != null && _prop.Bow > 0f)
                _head.rotation = Quaternion.AngleAxis(BowDegrees * _prop.Bow, transform.right) * _head.rotation;
            if (_lookWeight <= 0f)
                return;

            Vector3 toTarget = _lookTarget - _head.position;
            toTarget.y = Mathf.Clamp(toTarget.y, -0.5f, 0.5f);
            float angle = Mathf.Clamp(Vector3.SignedAngle(transform.forward, new Vector3(toTarget.x, 0f, toTarget.z), Vector3.up), -MaxHeadTurn, MaxHeadTurn);
            float smooth = _lookWeight * _lookWeight * (3f - 2f * _lookWeight);
            _head.rotation = Quaternion.AngleAxis(angle * smooth, Vector3.up) * _head.rotation;
        }

        private Transform FindHead()
        {
            if (_animator != null && _animator.isHuman)
                return _animator.GetBoneTransform(HumanBodyBones.Head);
            foreach (Transform child in GetComponentsInChildren<Transform>())
            {
                if (child.name.EndsWith("Head", System.StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            return null;
        }

        internal void ResetAttention()
        {
            _isLooking = false;
            _lookWeight = 0f;
            Attention = default;
        }

        // Capsules have no animation, so they shrink to sit and nod to talk or greet.
        private void ShowCapsule(string animation, bool isSitting, bool isGreeting)
        {
            float nod = isGreeting ? Mathf.Sin(Time.time * 14f) * 0.08f : animation == "Talk" ? Mathf.Sin(Time.time * 9f) * 0.03f : 0f;
            transform.localScale = Vector3.Scale(_ownScale, new Vector3(1f, (isSitting ? 0.7f : 1f) + nod, 1f)) * _scale;
        }

        private void SetAnimation(string animation)
        {
            if (animation == _shownAnimation)
                return;
            SetBool(_shownAnimation, false);
            SetBool(animation, true);
            _shownAnimation = animation;
        }

        private void SetGreeting(bool isGreeting)
        {
            if (isGreeting == _isGreeting)
                return;
            _isGreeting = isGreeting;
            SetBool("Greet", isGreeting);
        }

        private void SetBool(string parameter, bool isOn)
        {
            int id = Animator.StringToHash(parameter);
            if (_bools.Contains(id))
                _animator.SetBool(id, isOn);
        }
    }
}
