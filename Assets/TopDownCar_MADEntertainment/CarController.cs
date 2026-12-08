using UnityEngine;
using System.Collections;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum controlMode
{
	KeyBoard,Touch
}

public class CarController : MonoBehaviour 
{

	public controlMode CarControlMode;

	public float MaxSpeed = 7.0f;
	public float MaxSteer = 2.0f;
	public float Breaks = 0.2f;

	[SerializeField]
	float Acceleration = 0.0f;
	float Steer = 0.0f;

	bool AccelFwd, AccelBwd;
	bool TouchAccel,TouchBack,TouchBreaks;
	bool SteerLeft, SteerRight;

	// Proje sadece yeni Input System'e ayarli; eski Input.GetKey her karede hata verir.
	// Bu yardimci her iki sistemle de calisir.
	static bool KeyHeld (KeyCode key)
	{
#if ENABLE_INPUT_SYSTEM
		Keyboard kb = Keyboard.current;
		if (kb == null) return false;
		switch (key)
		{
			case KeyCode.UpArrow: return kb.upArrowKey.isPressed;
			case KeyCode.DownArrow: return kb.downArrowKey.isPressed;
			case KeyCode.LeftArrow: return kb.leftArrowKey.isPressed;
			case KeyCode.RightArrow: return kb.rightArrowKey.isPressed;
			case KeyCode.Space: return kb.spaceKey.isPressed;
			default: return false;
		}
#else
		return Input.GetKey (key);
#endif
	}

	void Start () 
	{
	
	}

	void FixedUpdate () 
	{
		if (CarControlMode == controlMode.KeyBoard) 
		{
			if (KeyHeld (KeyCode.UpArrow))
				Accel (1);													//Accelerate in forward direction
			else if (KeyHeld (KeyCode.DownArrow))
				Accel (-1);													//Accelerate in backward direction
			else if (KeyHeld (KeyCode.Space)) 
			{
				if (AccelFwd)
					StopAccel (1, Breaks);									//Breaks while in forward direction
				else if (AccelBwd)
					StopAccel (-1, Breaks);									//Breaks while in backward direction
			} 
			else 
			{
				if (AccelFwd)
					StopAccel (1, 0.1f);									//Applies breaks slowly if no key is pressed while in forward direction
				else if (AccelBwd)
					StopAccel (-1, 0.1f);									//Applies breaks slowly if no key is pressed while in backward direction
			}
		}

		if (CarControlMode == controlMode.Touch) 
		{
			if (TouchAccel)
				Accel (1);
			else if(TouchBack)
				Accel (-1);
			else if(TouchBreaks)
			{
				if (AccelFwd)
					StopAccel (1, Breaks);
				else if (AccelBwd)
					StopAccel (-1, Breaks);	
			}
			else
			{
				if (AccelFwd)
					StopAccel (1, 0.1f);
				else if (AccelBwd)
					StopAccel (-1, 0.1f);
			}
		}
	}

	// Functions to be called from Onscreen buttons for touch input.
	public void SetTouchAccel(bool TouchState)
	{
		TouchAccel = TouchState;
	}

	public void SetTouchBack(bool TouchState)
	{
		TouchBack = TouchState;
	}

	public void SetTouchBreaks(bool TouchState)
	{
		TouchBreaks = TouchState;
	}

	public void SetSteerLeft(bool TouchState)
	{
		SteerLeft = TouchState;
	}

	public void SetSteerRight(bool TouchState)
	{
		SteerRight = TouchState;
	}

	public void Accel(int Direction)
	{
		if (Direction == 1) 
		{
			AccelFwd = true;
			if (Acceleration <= MaxSpeed) 
			{
				Acceleration += 0.05f;
			}

			if(CarControlMode == controlMode.KeyBoard)
			{
				if (KeyHeld (KeyCode.LeftArrow))
					transform.Rotate (Vector3.forward * Steer);				//Steer left
				if (KeyHeld (KeyCode.RightArrow))
					transform.Rotate (Vector3.back * Steer);				//steer right
			}
			else if(CarControlMode == controlMode.Touch)
			{
				if(SteerLeft)
					transform.Rotate (Vector3.forward * Steer);
				else if(SteerRight)
					transform.Rotate (Vector3.back * Steer);
			}
		} 
		else if (Direction == -1) 
		{
			AccelBwd = true;
			if ((-1 * MaxSpeed) <= Acceleration) 
			{
				Acceleration -= 0.05f;
			}

			if(CarControlMode == controlMode.KeyBoard)
			{
				if (KeyHeld (KeyCode.LeftArrow))
					transform.Rotate (Vector3.back * Steer);				//Steer left (while in reverse direction)
				if (KeyHeld (KeyCode.RightArrow))
					transform.Rotate (Vector3.forward * Steer);				//Steer left (while in reverse direction)
			}
			else if(CarControlMode == controlMode.Touch)
			{
				if(SteerLeft)
					transform.Rotate (Vector3.forward * Steer);
				else if(SteerRight)
					transform.Rotate (Vector3.back * Steer);
			}
		}
			
		if (Steer <= MaxSteer)
			Steer += 0.01f;

		if(CarControlMode == controlMode.Touch)
			transform.Translate (Vector2.up * Acceleration * Time.deltaTime);
		else if(CarControlMode == controlMode.KeyBoard)
			transform.Translate (Vector2.up * Acceleration * Time.deltaTime);
	}

	public void StopAccel(int Direction, float BreakingFactor)
	{
		if (Direction == 1) 
		{
			if (Acceleration >= 0.0f) 
			{
				Acceleration -= BreakingFactor;

				if (CarControlMode == controlMode.KeyBoard) 
				{
					if (KeyHeld (KeyCode.LeftArrow))
						transform.Rotate (Vector3.forward * Steer);
					if (KeyHeld (KeyCode.RightArrow))
						transform.Rotate (Vector3.back * Steer);
				}
				else if(CarControlMode == controlMode.Touch)
				{
					if(SteerLeft)
						transform.Rotate (Vector3.forward * Steer);
					else if(SteerRight)
						transform.Rotate (Vector3.back * Steer);
				}
			}
			else
				AccelFwd = false;
		} 
		else if (Direction == -1) 
		{
			if(Acceleration <= 0.0f)
			{
				Acceleration += BreakingFactor;

				if (CarControlMode == controlMode.KeyBoard) 
				{
					if (KeyHeld (KeyCode.LeftArrow))
						transform.Rotate (Vector3.back * Steer);
					if (KeyHeld (KeyCode.RightArrow))
						transform.Rotate (Vector3.forward * Steer);
				}
				else if(CarControlMode == controlMode.Touch)
				{
					if(SteerLeft)
						transform.Rotate (Vector3.forward * Steer);
					else if(SteerRight)
						transform.Rotate (Vector3.back * Steer);
				}
			}
			else
				AccelBwd = false;
		}

		if (Steer >= 0.0f)
			Steer -= 0.01f;

		transform.Translate (Vector2.up * Acceleration * Time.deltaTime);
	}
}
